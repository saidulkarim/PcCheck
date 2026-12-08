using System.Diagnostics;
using Diagnostics.Core;
using System.Drawing;
using System.Windows.Forms;

namespace Diagnostics.Windows;

public sealed class CameraTest : IDiagnosticTest
{
    public string Name => "Camera";
    public int Weight => 1;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                using var form = new CameraTestForm();
                form.ShowDialog();
                return form.Result switch
                {
                    true => new TestResult(Name, 100, "User confirmed camera preview works", Weight),
                    false => new TestResult(Name, 0, "User reported a camera problem", Weight),
                    null => new TestResult(Name, 0, "Camera check skipped or cancelled", Weight, true)
                };
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class CameraTestForm : Form
    {
        private readonly Label status = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Open the Windows Camera app, check the live preview, then close it and return here. " +
                "You may optionally take a photo or short video in that app. PcCheck does not capture or save media. " +
                "The Camera app may save captures to your Camera Roll."
        };
        private readonly Button open = new() { Text = "Open Camera app", AutoSize = true };
        private readonly Button pass = new() { Text = "Preview works", AutoSize = true, Enabled = false };

        public bool? Result { get; private set; }

        public CameraTestForm()
        {
            Text = "Camera Test";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(620, 280);
            MinimumSize = new Size(520, 240);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var fail = new Button { Text = "Report problem", AutoSize = true };
            var skip = new Button { Text = "Skip", AutoSize = true };

            open.Click += (_, _) => OpenCamera();
            pass.Click += (_, _) => { Result = true; Close(); };
            fail.Click += (_, _) => { Result = false; Close(); };
            skip.Click += (_, _) => { Result = null; Close(); };

            footer.Controls.Add(skip);
            footer.Controls.Add(fail);
            footer.Controls.Add(pass);
            footer.Controls.Add(open);
            Controls.Add(status);
            Controls.Add(footer);
        }

        private void OpenCamera()
        {
            try
            {
                Process.Start(new ProcessStartInfo("microsoft.windows.camera:") { UseShellExecute = true });
                open.Enabled = false;
                pass.Enabled = true;
                status.Text = "Camera app opened. Check the preview, optionally capture media there, close the app, and return here. " +
                    "PcCheck does not capture or save media; the Camera app may save captures to your Camera Roll.";
            }
            catch (Exception ex)
            {
                status.Text = "Could not open the Windows Camera app: " + ex.Message + " You can skip this check.";
            }
        }
    }
}
