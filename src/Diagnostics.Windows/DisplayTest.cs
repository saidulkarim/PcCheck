using Diagnostics.Core;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Diagnostics.Windows;

public sealed class DisplayTest : IDiagnosticTest
{
    public string Name => "Display";
    public int Weight => 1;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                if (MessageBox.Show(
                    "The test will fill the entire primary display. Press Space to change patterns or Escape to cancel.",
                    "Display Test", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                    return new TestResult(Name, 0, "Display check cancelled", Weight, true);

                using var form = new DisplayTestForm();
                form.ShowDialog();
                return form.Result switch
                {
                    true => new TestResult(Name, 100, "User confirmed all patterns displayed correctly", Weight),
                    false => new TestResult(Name, 0, "User reported visible display defects", Weight),
                    null => new TestResult(Name, 0, "Display check cancelled", Weight, true)
                };
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class DisplayTestForm : Form
    {
        private static readonly (string Name, Color Color)[] Patterns =
        {
            ("Black", Color.Black),
            ("White", Color.White),
            ("Red", Color.Red),
            ("Green", Color.Lime),
            ("Blue", Color.Blue),
            ("Checkerboard", Color.White)
        };

        private readonly Panel canvas = new() { Dock = DockStyle.Fill };
        private int index;

        public bool? Result { get; private set; }

        public DisplayTestForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen?.Bounds ?? Screen.FromPoint(Cursor.Position).Bounds;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;

            canvas.Paint += PaintPattern;

            Controls.Add(canvas);
            KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Escape) { Result = null; Close(); }
                else if (e.KeyCode == Keys.Space) Advance();
            };
            UpdatePattern();
        }

        private void Advance()
        {
            if (index < Patterns.Length - 1)
            {
                index++;
                UpdatePattern();
                return;
            }

            var answer = MessageBox.Show(this,
                "Did every pattern display correctly, with no visible defects?",
                "Display Test", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            Result = answer switch
            {
                DialogResult.Yes => true,
                DialogResult.No => false,
                _ => null
            };
            Close();
        }

        private void UpdatePattern()
        {
            canvas.BackColor = Patterns[index].Color;
            canvas.Invalidate();
        }

        private void PaintPattern(object? sender, PaintEventArgs e)
        {
            if (index != Patterns.Length - 1) return;
            const int cell = 32;
            using var brush = new SolidBrush(Color.Black);
            e.Graphics.SmoothingMode = SmoothingMode.None;
            for (int y = 0; y < canvas.Height; y += cell)
                for (int x = 0; x < canvas.Width; x += cell)
                    if (((x / cell) + (y / cell)) % 2 == 0)
                        e.Graphics.FillRectangle(brush, x, y, cell, cell);
        }
    }
}
