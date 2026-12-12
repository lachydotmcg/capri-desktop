using Avalonia.Controls;

namespace CapriDesktop
{
    internal sealed partial class Pet
    {
        private Mainframe glassModel;

        internal Mainframe GlassModel
        {
            get
            {
                if (glassModel == null) glassModel = new Mainframe(this);
                return glassModel;
            }
        }

        internal Window GlassOwner { get { return glassWindow != null && glassWindow.IsVisible ? glassWindow : null; } }
    }
}
