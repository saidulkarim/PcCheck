using Diagnostics.Core;
using System.Drawing;
using System.Windows.Forms;

namespace Diagnostics.Windows;

public sealed class PointerTest : IDiagnosticTest
{
    public string Name => "Mouse / Touchpad";
    public int Weight => 1;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                using var form = new PointerTestForm();
                form.ShowDialog();
                return form.Result ?? new TestResult(Name, 0, "Pointer check cancelled", Weight, true);
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class PointerTestForm : Form
    {
        private const string TestName = "Mouse / Touchpad";
        private const int TestWeight = 1;
        private static readonly string[] Devices = { "Mouse", "Built-in touchpad" };
        private readonly Panel testArea = new()
        {
            Dock = DockStyle.Fill,
            BackColor = Color.WhiteSmoke,
            BorderStyle = BorderStyle.FixedSingle,
            Cursor = Cursors.Cross
        };
        private readonly Label instruction = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label status = new() { Dock = DockStyle.Bottom, Height = 32, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Button pass = new() { Text = "Pass this device", AutoSize = true, Enabled = false };
        private readonly List<string> outcomes = new();
        private Point? startPoint;
        private bool moved;
        private bool clicked;
        private int deviceIndex;

        public TestResult? Result { get; private set; }

        public PointerTestForm()
        {
            Text = "Mouse and Touchpad Test";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(720, 480);
            MinimumSize = new Size(560, 360);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var cancel = new Button { Text = "Finish / Cancel", AutoSize = true };
            var skip = new Button { Text = "Skip / not available", AutoSize = true };
            var report = new Button { Text = "Report failure", AutoSize = true };
            pass.Click += (_, _) => EndPhase(passed: true);
            skip.Click += (_, _) => EndPhase(passed: null);
            report.Click += (_, _) => EndPhase(passed: false);
            cancel.Click += (_, _) => Finish(cancelled: true);
            footer.Controls.Add(cancel);    
            footer.Controls.Add(skip);
            footer.Controls.Add(report);
            footer.Controls.Add(pass);

            var header = new Panel { Dock = DockStyle.Top, Height = 70 };
            header.Controls.Add(instruction);
            Controls.Add(testArea);
            Controls.Add(status);
            Controls.Add(footer);
            Controls.Add(header);

            testArea.Paint += (_, e) =>
            {
                const int size = 10;
                using var pen = new Pen(Color.LightGray);
                for (int x = 0; x < testArea.Width; x += size)
                    e.Graphics.DrawLine(pen, x, 0, x, testArea.Height);
                for (int y = 0; y < testArea.Height; y += size)
                    e.Graphics.DrawLine(pen, 0, y, testArea.Width, y);
            };
            testArea.MouseEnter += (_, _) => startPoint = null;
            testArea.MouseMove += RecordMovement;
            testArea.MouseDown += (_, _) =>
            {
                clicked = true;
                UpdateStatus();
            };
            UpdatePhase();
        }

        private void RecordMovement(object? sender, MouseEventArgs e)
        {
            if (startPoint is null) startPoint = e.Location;
            else if (Math.Abs(e.X - startPoint.Value.X) > 4 || Math.Abs(e.Y - startPoint.Value.Y) > 4)
                moved = true;
            UpdateStatus();
        }

        private void UpdatePhase()
        {
            moved = false;
            clicked = false;
            startPoint = null;
            instruction.Text = $"Phase {deviceIndex + 1} of {Devices.Length}: use the {Devices[deviceIndex]}. " +
                "Move the pointer around this panel, then click or tap inside it. " +
                "The application cannot identify which physical device generated pointer input.";
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            status.Text = $"Movement: {(moved ? "detected" : "not detected")}    Click / tap: {(clicked ? "detected" : "not detected")}";
            pass.Enabled = moved && clicked;
        }

        private void EndPhase(bool? passed)
        {
            outcomes.Add(passed switch
            {
                true => $"{Devices[deviceIndex]} passed",
                false => $"{Devices[deviceIndex]} failed",
                _ => $"{Devices[deviceIndex]} skipped"
            });

            if (passed == false)
            {
                Finish(failed: true);
                return;
            }

            deviceIndex++;
            if (deviceIndex == Devices.Length) Finish();
            else UpdatePhase();
        }

        private void Finish(bool failed = false, bool cancelled = false)
        {
            if (cancelled && deviceIndex < Devices.Length)
                outcomes.Add($"{Devices[deviceIndex]} not completed");
            bool anyPassed = outcomes.Any(x => x.EndsWith("passed", StringComparison.Ordinal));
            string details = outcomes.Count == 0 ? "No pointer devices tested" : string.Join(", ", outcomes);
            Result = failed
                ? new TestResult(TestName, 0, details, TestWeight)
                : anyPassed
                    ? new TestResult(TestName, 100, details, TestWeight)
                    : new TestResult(TestName, 0, details, TestWeight, true);
            Close();
        }
    }
}
