using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace EzeeUI.Wpf.Gallery
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (e.Args.Length == 2 && e.Args[0] == "--capture-parity")
            {
                var output = Path.GetFullPath(e.Args[1]);
                Directory.CreateDirectory(output);
                var parity = new ParityWindow { ShowInTaskbar = false };
                MainWindow = parity;
                parity.Show();
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
                {
                    try { await parity.RunSmokeAsync(output); Environment.ExitCode = 0; Shutdown(0); }
                    catch (Exception ex) { File.WriteAllText(Path.Combine(output,"parity-smoke.txt"),"FAIL: "+ex); Environment.ExitCode=1; Shutdown(1); }
                }));
                return;
            }
            var window = new GalleryWindow();
            MainWindow = window;
            if (e.Args.Length != 2 || e.Args[0] != "--capture")
            {
                window.Show();
                return;
            }
            // Run the same genuine WPF window, then exercise and render its visual tree on the STA dispatcher.
            try
            {
                var output = Path.GetFullPath(e.Args[1]);
                Directory.CreateDirectory(output);
                window.ShowInTaskbar = false;
                window.Show();
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    try
                    {
                        window.RunSmoke();
                        window.SaveCapture(Path.Combine(output, "wpf-gallery-light.png"));
                        window.SetDark(true);
                        window.UpdateLayout();
                        window.SaveCapture(Path.Combine(output, "wpf-gallery-dark.png"));
                        File.WriteAllText(Path.Combine(output, "smoke.txt"), "PASS: native WPF grid paging/search/sort, hidden columns, collection changes, typed number bounds, native dropdown selection and popup, theme switch, and rendered PNG captures. Synthetic data only.");
                        Environment.ExitCode = 0;
                        Shutdown(0);
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(Path.Combine(output, "smoke.txt"), "FAIL: " + ex);
                        Environment.ExitCode = 1;
                        Shutdown(1);
                    }
                }));
            }
            catch (Exception)
            {
                Environment.ExitCode = 1;
                Shutdown(1);
            }
        }
    }
}
