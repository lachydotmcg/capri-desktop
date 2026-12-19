CREATE TABLE luna_days (
  day TEXT NOT NULL,
  device TEXT NOT NULL,
  chats INTEGER NOT NULL DEFAULT 0,
  glances INTEGER NOT NULL DEFAULT 0,
  spent INTEGER NOT NULL DEFAULT 0,
  held INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (day, device)
);
CREATE INDEX luna_days_day ON luna_days (day);

CREATE TABLE luna_streaks (
  device TEXT PRIMARY KEY NOT NULL,
  streak INTEGER NOT NULL DEFAULT 1,
  last_day TEXT NOT NULL
);

CREATE TABLE luna_passes (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  device TEXT NOT NULL,
  tier TEXT NOT NULL,
  chat_limit INTEGER NOT NULL,
  glance_limit INTEGER NOT NULL,
  watch_min INTEGER NOT NULL DEFAULT 30,
  created INTEGER NOT NULL,
  expires INTEGER NOT NULL,
  day TEXT NOT NULL,
  address TEXT NOT NULL,
  network TEXT NOT NULL,
  redemption TEXT UNIQUE NOT NULL,
  off INTEGER NOT NULL DEFAULT 0
);
CREATE INDEX luna_passes_device_exp ON luna_passes (device, expires);
CREATE INDEX luna_passes_device_day ON luna_passes (device, day);
CREATE INDEX luna_passes_address_day ON luna_passes (address, day);
CREATE INDEX luna_passes_network_day ON luna_passes (network, day);
