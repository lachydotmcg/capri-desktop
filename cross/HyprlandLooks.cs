using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CapriDesktop
{
    internal sealed partial class HyprlandDesktop
    {
        internal const double ZoomIn = 2;
        internal const string Grey = "#version 300 es\nprecision highp float;\nin vec2 v_texcoord;\nuniform sampler2D tex;\nout vec4 fragColor;\nvoid main() {\n    vec4 c = texture(tex, v_texcoord);\n    float g = dot(c.rgb, vec3(0.2126, 0.7152, 0.0722));\n    fragColor = vec4(vec3(g), c.a);\n}\n";
        private string shaderBefore;

        internal string Zoom(bool on) => ZoomAsync(on, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<string> ZoomAsync(bool on, CancellationToken cancellation)
        {
            await EnsureDialect(cancellation).ConfigureAwait(false);
            string factor = on ? "2.0" : "1.0";
            await Set("cursor", "zoom_factor", factor, false, cancellation).ConfigureAwait(false);
            return on ? "Zoomed in around your cursor. Say zoom out to go back." : "Zoomed back out.";
        }

        internal bool Greyed { get { return Option("decoration:screen_shader").EndsWith("capri-grey.frag", StringComparison.Ordinal); } }

        internal string Filter(bool on, string folder) => FilterAsync(on, folder, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<string> FilterAsync(bool on, string folder, CancellationToken cancellation)
        {
            await EnsureDialect(cancellation).ConfigureAwait(false);
            string shader = Path.Combine(folder, "capri-grey.frag");
            if (on)
            {
                string now = Option("decoration:screen_shader");
                if (!now.EndsWith("capri-grey.frag", StringComparison.Ordinal)) shaderBefore = now;
                Directory.CreateDirectory(folder);
                File.WriteAllText(shader, Grey);
                await Set("decoration", "screen_shader", shader, true, cancellation).ConfigureAwait(false);
                return "Turned on a grey colour filter. Say colour filters again to turn it off.";
            }
            await Set("decoration", "screen_shader", shaderBefore ?? "", true, cancellation).ConfigureAwait(false);
            shaderBefore = null;
            return "Turned the colour filter off.";
        }

        internal bool CloseWindow(string address) => CloseWindowAsync(address, CancellationToken.None).GetAwaiter().GetResult();

        internal async Task<bool> CloseWindowAsync(string address, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(address) || !System.Text.RegularExpressions.Regex.IsMatch(address, "^0x[0-9a-fA-F]+$")) return false;
            await EnsureDialect(cancellation).ConfigureAwait(false);
            string reply = await Request("/dispatch " + (lua.Value ? "hl.dsp.window.close({window=\"address:" + address + "\"})" : "closewindow address:" + address), cancellation).ConfigureAwait(false);
            return reply.Trim() == "ok";
        }

        private string Option(string name)
        {
            try
            {
                using JsonDocument reply = JsonDocument.Parse(Request("j/getoption " + name, CancellationToken.None).GetAwaiter().GetResult());
                return reply.RootElement.TryGetProperty("str", out JsonElement text) ? text.GetString() ?? "" : "";
            }
            catch (Exception error) when (error is JsonException || error is InvalidOperationException || error is IOException || error is OperationCanceledException) { return ""; }
        }

        private async Task Set(string section, string key, string value, bool text, CancellationToken cancellation)
        {
            string reply = lua.Value
                ? await Request("/eval hl.config({" + section + "={" + key + "=" + (text ? "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : value) + "}}) return 'ok'", cancellation).ConfigureAwait(false)
                : await Request("/keyword " + section + ":" + key + " " + value, cancellation).ConfigureAwait(false);
            if (reply.Trim() != "ok") throw new InvalidOperationException("Hyprland didn't take that setting: " + reply.Trim());
        }
    }
}
