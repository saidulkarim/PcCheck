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
                    false => new TestResult(Name, 0,
                        form.MissedKeys.Count == 0 ? "No missed keys" : $"Missed keys: {string.Join(", ", form.MissedKeys)}", Weight),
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
        private sealed record KeySpec(Keys Code, string Label, int Width = 42);
        private static KeySpec Key(Keys key, string label, int width = 42) => new(key, label, width);

        private static readonly KeySpec[][] MainRows =
        {
            new[] { Key(Keys.Escape, "Esc", 48), Key(Keys.F1, "F1"), Key(Keys.F2, "F2"), Key(Keys.F3, "F3"), Key(Keys.F4, "F4"), Key(Keys.F5, "F5"), Key(Keys.F6, "F6"), Key(Keys.F7, "F7"), Key(Keys.F8, "F8"), Key(Keys.F9, "F9"), Key(Keys.F10, "F10"), Key(Keys.F11, "F11"), Key(Keys.F12, "F12") },
            new[] { Key(Keys.Oemtilde, "~"), Key(Keys.D1, "1"), Key(Keys.D2, "2"), Key(Keys.D3, "3"), Key(Keys.D4, "4"), Key(Keys.D5, "5"), Key(Keys.D6, "6"), Key(Keys.D7, "7"), Key(Keys.D8, "8"), Key(Keys.D9, "9"), Key(Keys.D0, "0"), Key(Keys.OemMinus, "-"), Key(Keys.Oemplus, "="), Key(Keys.Back, "Backspace", 76) },
            new[] { Key(Keys.Tab, "Tab", 58), Key(Keys.Q, "Q"), Key(Keys.W, "W"), Key(Keys.E, "E"), Key(Keys.R, "R"), Key(Keys.T, "T"), Key(Keys.Y, "Y"), Key(Keys.U, "U"), Key(Keys.I, "I"), Key(Keys.O, "O"), Key(Keys.P, "P"), Key(Keys.OemOpenBrackets, "["), Key(Keys.OemCloseBrackets, "]"), Key(Keys.OemPipe, "\\") },
            new[] { Key(Keys.CapsLock, "Caps", 66), Key(Keys.A, "A"), Key(Keys.S, "S"), Key(Keys.D, "D"), Key(Keys.F, "F"), Key(Keys.G, "G"), Key(Keys.H, "H"), Key(Keys.J, "J"), Key(Keys.K, "K"), Key(Keys.L, "L"), Key(Keys.OemSemicolon, ";"), Key(Keys.OemQuotes, "'"), Key(Keys.Enter, "Enter", 66) },
            new[] { Key(Keys.ShiftKey, "Shift", 72), Key(Keys.Z, "Z"), Key(Keys.X, "X"), Key(Keys.C, "C"), Key(Keys.V, "V"), Key(Keys.B, "B"), Key(Keys.N, "N"), Key(Keys.M, "M"), Key(Keys.Oemcomma, ","), Key(Keys.OemPeriod, "."), Key(Keys.OemQuestion, "/"), Key(Keys.ControlKey, "Ctrl", 54), Key(Keys.Menu, "Alt", 48), Key(Keys.Space, "Space", 150) }
        };

        private static readonly KeySpec[][] NavigationRows =
        {
            new[] { Key(Keys.Insert, "Ins"), Key(Keys.Delete, "Del") },
            new[] { Key(Keys.Home, "Home"), Key(Keys.End, "End") },
            new[] { Key(Keys.PageUp, "PgUp"), Key(Keys.PageDown, "PgDn") },
            new[] { Key(Keys.Left, "←"), Key(Keys.Up, "↑") },
            new[] { Key(Keys.Down, "↓"), Key(Keys.Right, "→") }
        };

        private static readonly KeySpec[][] NumpadRows =
        {
            new[] { Key(Keys.NumLock, "Num"), Key(Keys.Divide, "N/"), Key(Keys.Multiply, "N*"), Key(Keys.Subtract, "N-") },
            new[] { Key(Keys.NumPad7, "N7"), Key(Keys.NumPad8, "N8"), Key(Keys.NumPad9, "N9"), Key(Keys.Add, "N+") },
            new[] { Key(Keys.NumPad4, "N4"), Key(Keys.NumPad5, "N5"), Key(Keys.NumPad6, "N6") },
            new[] { Key(Keys.NumPad1, "N1"), Key(Keys.NumPad2, "N2"), Key(Keys.NumPad3, "N3") },
            new[] { Key(Keys.NumPad0, "N0", 86), Key(Keys.Decimal, "N.") }
        };

        private static readonly KeySpec[] AllKeys = MainRows.Concat(NavigationRows).Concat(NumpadRows).SelectMany(row => row).ToArray();
        private static readonly Keys[] RequiredKeys = AllKeys.Select(key => key.Code).Distinct().ToArray();

        private readonly Label status = new() { AutoSize = true, Location = new Point(12, 6) };
        private readonly Label oskStatus = new() { AutoSize = true, Location = new Point(12, 38) };
        private readonly ProgressBar progress = new() { Location = new Point(12, 68), Size = new Size(700, 18) };
        private readonly HashSet<Keys> pressed = new();
        private readonly Dictionary<Keys, List<Label>> keycaps = new();
        private readonly Button finish = new() { Text = "Finish", AutoSize = true, Enabled = false };
        private readonly Button report = new() { Text = "Report missing keys", AutoSize = true };

        public bool? Result { get; private set; }
        public List<string> MissedKeys { get; private set; } = new();

        public KeyboardTestForm()
        {
            Text = "Keyboard Test";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1200, 680);
            MinimumSize = new Size(1000, 620);
            KeyPreview = true;
            AcceptButton = null;
            CancelButton = null;

            var intro = new Label
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = new Padding(12),
                Text = "Press the physical keys; detected keys highlight green. This ANSI-style layout may differ from your keyboard. " +
                    "The Windows On-Screen Keyboard opens for reference, but its clicks may count as input."
            };
            var summary = new Panel { Dock = DockStyle.Top, Height = 106 };
            summary.Controls.Add(status);
            summary.Controls.Add(oskStatus);
            summary.Controls.Add(progress);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(8) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 13));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17));
            body.Controls.Add(CreateGroup("Keyboard", MainRows), 0, 0);
            body.Controls.Add(CreateGroup("Navigation", NavigationRows), 1, 0);
            body.Controls.Add(CreateGroup("Numpad", NumpadRows), 2, 0);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var cancel = new Button { Text = "Cancel", AutoSize = true };
            finish.Click += (_, _) => { Result = true; Close(); };
            cancel.Click += (_, _) => { Result = null; Close(); };
            report.Click += (_, _) => ReportMissingKeys();
            footer.Controls.Add(cancel);
            footer.Controls.Add(report);
            footer.Controls.Add(finish);

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(summary);
            Controls.Add(intro);

            KeyDown += RecordKey;
            Shown += (_, _) => LaunchOnScreenKeyboard();
            progress.Maximum = RequiredKeys.Length;
            UpdateStatus();
        }

        private Control CreateGroup(string title, KeySpec[][] rows)
        {
            var group = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(4) };
            group.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            group.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            group.Controls.Add(new Label { Text = title, Dock = DockStyle.Fill, Height = 26, TextAlign = ContentAlignment.MiddleCenter }, 0, 0);

            var rowContainer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(2)
            };
            foreach (var row in rows)
            {
                var line = new FlowLayoutPanel
                {
                    AutoSize = true,
                    WrapContents = false,
                    FlowDirection = FlowDirection.LeftToRight,
                    Margin = new Padding(0, 2, 0, 2)
                };
                foreach (var spec in row)
                {
                    var keycap = new Label
                    {
                        Text = spec.Label,
                        Size = new Size(spec.Width, 40),
                        Margin = new Padding(2),
                        BorderStyle = BorderStyle.FixedSingle,
                        BackColor = Color.FromArgb(245, 245, 245),
                        ForeColor = Color.FromArgb(35, 35, 35),
                        TextAlign = ContentAlignment.MiddleCenter
                    };
                    if (!keycaps.TryGetValue(spec.Code, out var labels))
                        keycaps[spec.Code] = labels = new List<Label>();
                    labels.Add(keycap);
                    line.Controls.Add(keycap);
                }
                rowContainer.Controls.Add(line);
            }
            group.Controls.Add(rowContainer, 0, 1);
            return group;
        }

        private void RecordKey(object? sender, KeyEventArgs e)
        {
            MarkKey(e.KeyCode);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Enter)
            {
                MarkKey(Keys.Enter);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        private void MarkKey(Keys key)
        {
            if (!keycaps.TryGetValue(key, out var labels) || !pressed.Add(key)) return;
            foreach (var keycap in labels)
            {
                keycap.BackColor = Color.SeaGreen;
                keycap.ForeColor = Color.White;
            }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            status.Text = $"Detected {pressed.Count} of {RequiredKeys.Length} keys ({pressed.Count * 100 / RequiredKeys.Length}%).";
            progress.Value = pressed.Count;
            finish.Enabled = pressed.Count == RequiredKeys.Length;
        }

        private void ReportMissingKeys()
        {
            MissedKeys = AllKeys.Where(key => !pressed.Contains(key.Code)).Select(key => key.Label).ToList();
            Result = false;
            Close();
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
