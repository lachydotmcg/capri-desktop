using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CapriDesktop
{
    internal interface IGlassPaced
    {
        int Pace(double now);
    }

    internal sealed partial class MainframeGlass
    {
        internal const int Home = 0, Calls = 1, Mods = 2, Settings = 3;
        internal static Func<MainframeGlass, GlassPage> FirstRun;

        internal readonly Companion Capri;
        internal readonly Mainframe Old;
        internal readonly GlassCapri Portrait;
        internal readonly GlassPage[] Tabs = new GlassPage[4];

        internal int Tab { get { throw new NotImplementedException(); } }
        internal GlassPage Current { get { throw new NotImplementedException(); } }

        internal void Go(int tab) { throw new NotImplementedException(); }
        internal void Show(GlassPage page) { throw new NotImplementedException(); }
        internal void Back() { throw new NotImplementedException(); }
        internal void Changed() { throw new NotImplementedException(); }
        internal void UseLegacy() { throw new NotImplementedException(); }
        internal void OpenSheet(string name) { throw new NotImplementedException(); }
        internal void Say(string line) { throw new NotImplementedException(); }
        internal void FocusSearch() { throw new NotImplementedException(); }

        internal static IGlassScene Shot(string name) { return null; }
        internal static void Smoke(List<string> checks) { }
    }
}
