using System.Diagnostics;
using Diagnostics.Core;
using System.Drawing;
using System.Windows.Forms;

namespace Diagnostics.Windows;

public sealed class KeyboardTest : IDiagnosticTest
{
    public string Name => "Keyboard";
    public int Weight => 1;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                using var form = new KeyboardTestForm();
                form.ShowDialog();
                return form.Result switch
                {
                    true => new TestResult(Name, 100, "All listed keys were detected", Weight),
                    false => new TestResult(Name, 0, "User reported a key that did not respond", Weight),
                    null => new TestResult(Name, 0, "Keyboard check cancelled", Weight, true)
                };
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class KeyboardTestForm : Form
    {
        private static readonly Keys[] RequiredKeys =
            Enumerable.Range((int)Keys.A, 26).Select(x => (Keys)x)
                .Concat(Enumerable.Range((int)Keys.D0, 10).Select(x => (Keys)x))
                .Concat(Enumerable.Range((int)Keys.NumPad0, 10).Select(x => (Keys)x))
                .Concat(Enumerable.Range((int)Keys.F1, 12).Select(x => (Keys)x))
                .Concat(new[]
                {
                    Keys.Escape, Keys.Tab, Keys.CapsLock, Keys.ShiftKey, Keys.ControlKey,
                    Keys.Menu, Keys.Space, Keys.Enter, Keys.Back, Keys.Oemtilde,
                    Keys.OemMinus, Keys.Oemplus, Keys.OemOpenBrackets, Keys.OemCloseBrackets,
                    Keys.OemPipe, Keys.OemSemicolon, Keys.OemQuotes, Keys.Oemcomma,
                    Keys.OemPeriod, Keys.OemQuestion, Keys.Insert, Keys.Delete, Keys.Home,
                    Keys.End, Keys.PageUp, Keys.PageDown, Keys.Left, Keys.Right,
                    Keys.Up, Keys.Down, Keys.NumLock, Keys.Divide, Keys.Multiply,
                    Keys.Subtract, Keys.Add, Keys.Decimal
                })
                .Distinct()
                .ToArray();

        private readonly Label status = new() { AutoSize = true, Padding = new Padding(12) };
        private readonly Label oskStatus = new() { AutoSize = true, Padding = new Padding(12) };
        private readonly ListBox keys = new() { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly HashSet<Keys> pressed = new();
        private readonly Dictionary<Keys, int> keyRows = new();
        private readonly Button finish = new() { Text = "Finish", AutoSize = true, Enabled = false };

        public bool? Result { get; private set; }

        public KeyboardTestForm()
        {
            Text = "Keyboard Test";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(640, 520);
            MinimumSize = new Size(520, 400);
            KeyPreview = true;

            var intro = new Label
            {
                Dock = DockStyle.Top,
                Height = 62,
                Padding = new Padding(12),
                Text = "Press every key listed below on the physical keyboard. The Windows On-Screen Keyboard opens for reference; " +
                    "clicking it may count as input and does not verify physical key hardware."
            };
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var cancel = new Button { Text = "Cancel", AutoSize = true };
            var report = new Button { Text = "Report missed key", AutoSize = true };
            finish.Click += (_, _) => { Result = true; Close(); };
            cancel.Click += (_, _) => { Result = null; Close(); };
            report.Click += (_, _) => { Result = false; Close(); };
            footer.Controls.Add(cancel);
            footer.Controls.Add(report);
            footer.Controls.Add(finish);

            var top = new Panel { Dock = DockStyle.Top, Height = 82 };
            status.Location = new Point(12, 4);
            oskStatus.Location = new Point(12, 42);
            top.Controls.Add(oskStatus);
            top.Controls.Add(status);
            Controls.Add(keys);
            Controls.Add(footer);
            Controls.Add(top);
            Controls.Add(intro);

            KeyDown += RecordKey;
            Shown += (_, _) => LaunchOnScreenKeyboard();
            UpdateStatus();
            PopulateKeys();
        }

        private void RecordKey(object? sender, KeyEventArgs e)
        {
            var key = e.KeyCode;
            if (keyRows.TryGetValue(key, out int row))
            {
                pressed.Add(key);
                keys.Items[row] = $"[x] {key}";
                UpdateStatus();
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void PopulateKeys()
        {
            keys.BeginUpdate();
            foreach (var key in RequiredKeys)
            {
                keyRows[key] = keys.Items.Count;
                keys.Items.Add($"{(pressed.Contains(key) ? "[x]" : "[ ]")} {key}");
            }
            keys.EndUpdate();
        }

        private void UpdateStatus()
        {
            status.Text = $"Detected {pressed.Count} of {RequiredKeys.Length} keys. " +
                (pressed.Count == RequiredKeys.Length ? "All listed keys detected." : "Keep this window focused while testing.");
            finish.Enabled = pressed.Count == RequiredKeys.Length;
        }

        private void LaunchOnScreenKeyboard()
        {
            try
            {
                Process.Start(new ProcessStartInfo("osk.exe") { UseShellExecute = true });
                oskStatus.Text = "Windows On-Screen Keyboard launched.";
            }
            catch (Exception ex)
            {
                oskStatus.Text = "Could not launch Windows On-Screen Keyboard: " + ex.Message;
            }
            Activate();
            Focus();
        }
    }
}
