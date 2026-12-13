#define _GNU_SOURCE
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/prctl.h>
#include <wayland-client.h>
#include "idle-notify.h"

static struct wl_seat *seat;
static struct ext_idle_notifier_v1 *notifier;
static uint32_t notifier_version;

static void registry_global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    (void)data;
    if (strcmp(interface, wl_seat_interface.name) == 0 && seat == NULL)
        seat = wl_registry_bind(registry, name, &wl_seat_interface, 1);
    else if (strcmp(interface, ext_idle_notifier_v1_interface.name) == 0)
    {
        notifier_version = version < 2 ? version : 2;
        notifier = wl_registry_bind(registry, name, &ext_idle_notifier_v1_interface, notifier_version);
    }
}

static void registry_remove(void *data, struct wl_registry *registry, uint32_t name)
{
    (void)data; (void)registry; (void)name;
}

static const struct wl_registry_listener registry_listener = { registry_global, registry_remove };

static void idled(void *data, struct ext_idle_notification_v1 *notification)
{
    (void)data; (void)notification;
    puts("idle");
    fflush(stdout);
}

static void resumed(void *data, struct ext_idle_notification_v1 *notification)
{
    (void)data; (void)notification;
    puts("resumed");
    fflush(stdout);
}

static const struct ext_idle_notification_v1_listener idle_listener = { idled, resumed };

int main(int argc, char **argv)
{
    prctl(PR_SET_PDEATHSIG, SIGTERM);
    long timeout = argc > 1 ? strtol(argv[1], NULL, 10) : 1000;
    if (timeout < 100 || timeout > 86400000) timeout = 1000;
    struct wl_display *display = wl_display_connect(NULL);
    if (display == NULL) { fputs("no wayland display\n", stderr); return 2; }
    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &registry_listener, NULL);
    wl_display_roundtrip(display);
    if (seat == NULL || notifier == NULL) { fputs("ext-idle-notify-v1 unsupported\n", stderr); return 3; }
    struct ext_idle_notification_v1 *notification = notifier_version >= 2
        ? ext_idle_notifier_v1_get_input_idle_notification(notifier, (uint32_t)timeout, seat)
        : ext_idle_notifier_v1_get_idle_notification(notifier, (uint32_t)timeout, seat);
    ext_idle_notification_v1_add_listener(notification, &idle_listener, NULL);
    puts("ready");
    fflush(stdout);
    while (wl_display_dispatch(display) != -1) { }
    return 0;
}
