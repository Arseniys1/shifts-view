using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace ShiftsView.Infrastructure
{
    public static class AppIcon
    {
        private static Icon _icon;
        private static bool _loaded;

        public static Icon Value
        {
            get
            {
                if (_loaded)
                {
                    return _icon;
                }

                _loaded = true;
                try
                {
                    var assembly = Assembly.GetExecutingAssembly();
                    using (var stream = assembly.GetManifestResourceStream("ShiftsView.app.ico"))
                    {
                        if (stream != null)
                        {
                            _icon = new Icon(stream);
                        }
                    }
                }
                catch (Exception)
                {
                    _icon = null;
                }

                if (_icon == null)
                {
                    try
                    {
                        _icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    }
                    catch (Exception)
                    {
                        _icon = null;
                    }
                }

                return _icon;
            }
        }
    }
}
