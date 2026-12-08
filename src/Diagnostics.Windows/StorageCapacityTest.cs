using System.Drawing;
using System.Security.Cryptography;
using System.Windows.Forms;
using Diagnostics.Core;

namespace Diagnostics.Windows;

public sealed class StorageCapacityTest : IDiagnosticTest
{
    public string Name => "Storage Capacity Verification";
    public int Weight => 2;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                using var form = new StorageCapacityTestForm();
                form.ShowDialog();
                return form.Result switch
                {
                    true => new TestResult(Name, 100, form.Details, Weight),
                    false => new TestResult(Name, 0, form.Details, Weight),
                    null => new TestResult(Name, 0, "Storage verification skipped or cancelled", Weight, true)
                };
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class StorageCapacityTestForm : Form
    {
        private const long GiB = 1024L * 1024 * 1024;
        private const long MinimumTestBytes = 100L * 1024 * 1024;
        private readonly ComboBox volumes = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown testSize = new()
        {
            DecimalPlaces = 2,
            Increment = 0.5m,
            Minimum = 0.1m,
            Maximum = 1000000m,
            Value = 1m,
            Width = 120
        };
        private readonly Label volumeInfo = new() { AutoSize = true, Padding = new Padding(8, 6, 8, 0) };
        private readonly Label status = new() { Dock = DockStyle.Fill, Padding = new Padding(8), TextAlign = ContentAlignment.MiddleLeft };
        private readonly ProgressBar progress = new() { Dock = DockStyle.Top, Height = 22, Minimum = 0, Maximum = 1000 };
        private readonly Button start = new() { Text = "Start verification", AutoSize = true };
        private readonly Button skipOrCancel = new() { Text = "Skip test", AutoSize = true };
        private CancellationTokenSource? cancellation;
        private bool running;
        private bool canStart;
        private bool finished;

        public bool? Result { get; private set; }
        public string Details { get; private set; } = "";

        public StorageCapacityTestForm()
        {
            Text = "Storage Capacity Verification";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(780, 430);
            MinimumSize = new Size(650, 380);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(12)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

            var intro = new Label
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                Text = "Optional free-space verification: PcCheck writes random-looking data to a new temporary file on the selected volume, " +
                    "flushes it, reads it back, and verifies the data. It does not overwrite existing files or raw sectors. " +
                    "The test leaves at least 1 GiB or 5% of current free space (whichever is larger). Large tests may take hours and cause substantial writes."
            };

            var volumeRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            volumeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            volumeRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            volumeRow.Controls.Add(new Label { Text = "Volume:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            volumeRow.Controls.Add(volumes, 1, 0);

            var sizeRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            sizeRow.Controls.Add(new Label { Text = "Test size (GiB):", AutoSize = true, Padding = new Padding(0, 6, 8, 0) });
            sizeRow.Controls.Add(testSize);
            sizeRow.Controls.Add(volumeInfo);

            var progressArea = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            progressArea.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            progressArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            progressArea.Controls.Add(progress, 0, 0);
            progressArea.Controls.Add(status, 0, 1);

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            footer.Controls.Add(skipOrCancel);
            footer.Controls.Add(start);

            layout.Controls.Add(intro, 0, 0);
            layout.Controls.Add(volumeRow, 0, 1);
            layout.Controls.Add(sizeRow, 0, 2);
            layout.Controls.Add(progressArea, 0, 3);
            layout.Controls.Add(footer, 0, 4);
            Controls.Add(layout);

            volumes.SelectedIndexChanged += (_, _) => UpdateVolume();
            start.Click += async (_, _) => await StartVerificationAsync();
            skipOrCancel.Click += (_, _) => SkipOrCancel();
            FormClosing += (_, e) =>
            {
                if (running)
                {
                    e.Cancel = true;
                    RequestCancellation();
                }
            };

            LoadVolumes();
        }

        private void LoadVolumes()
        {
            var available = new List<VolumeOption>();
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (!drive.IsReady || drive.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                    available.Add(new VolumeOption(drive.Name, drive.DriveType));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            volumes.DataSource = available;
            if (available.Count == 0)
            {
                status.Text = "No ready local or removable volumes are available.";
                start.Enabled = false;
            }
            else UpdateVolume();
        }

        private void UpdateVolume()
        {
            if (volumes.SelectedItem is not VolumeOption option) return;
            try
            {
                var drive = new DriveInfo(option.Root);
                long free = drive.AvailableFreeSpace;
                long reserve = GetReserve(free);
                long maximum = Math.Max(0, free - reserve);
                volumeInfo.Text = $"{free / (double)GiB:F2} GiB free; reserve {reserve / (double)GiB:F2} GiB; up to {maximum / (double)GiB:F2} GiB testable";
                decimal maximumGiB = (decimal)maximum / GiB;
                testSize.Maximum = Math.Max(testSize.Minimum, maximumGiB);
                if (testSize.Value > testSize.Maximum) testSize.Value = testSize.Maximum;
                bool enoughSpace = maximum >= MinimumTestBytes;
                canStart = enoughSpace;
                testSize.Enabled = enoughSpace;
                start.Enabled = enoughSpace && !running;
                status.Text = enoughSpace
                    ? "Choose a test size. A larger test checks more free space and is more likely to reveal a counterfeit capacity."
                    : "Not enough free space for the minimum test while preserving the safety reserve.";
            }
            catch (Exception ex)
            {
                volumeInfo.Text = "Free space unavailable";
                status.Text = "Cannot inspect this volume: " + ex.Message;
                canStart = false;
                start.Enabled = false;
            }
        }

        private async Task StartVerificationAsync()
        {
            if (running || volumes.SelectedItem is not VolumeOption option) return;
            long bytes = (long)(testSize.Value * GiB);
            long reserve;
            long free;
            try
            {
                var drive = new DriveInfo(option.Root);
                free = drive.AvailableFreeSpace;
                reserve = GetReserve(free);
            }
            catch (Exception ex)
            {
                status.Text = "Cannot inspect this volume: " + ex.Message;
                return;
            }

            if (bytes <= 0 || bytes > free - reserve)
            {
                UpdateVolume();
                status.Text = "Free space changed; select a smaller test size or free more space.";
                return;
            }

            var answer = MessageBox.Show(this,
                $"Write and verify {bytes / (double)GiB:F2} GiB on {option.Root}?\n\n" +
                $"This creates a temporary file, leaves at least {reserve / (double)GiB:F2} GiB or 5% free, and deletes the temporary file afterward. " +
                "It can take a long time and will generate substantial writes. Continue?",
                "Confirm storage test", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;

            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            running = true;
            SetRunningState(true);
            progress.Value = 0;
            status.Text = "Writing test data...";
            var progressReporter = new Progress<StorageTestProgress>(p =>
            {
                if (IsDisposed) return;
                progress.Value = (int)Math.Clamp(p.Fraction * progress.Maximum, 0, progress.Maximum);
                status.Text = p.Message;
            });

            try
            {
                var result = await Task.Run(
                    () => StorageCapacityVerifier.Verify(option.Root, bytes, token, progressReporter),
                    token);
                Result = result.Success;
                Details = result.Success
                    ? $"{bytes / (double)GiB:F2} GiB written and verified on {option.Root}; temporary file removed"
                    : $"Verification mismatch at byte {result.MismatchOffset}; temporary file removed";
                status.Text = result.Success ? "Verification passed. The temporary file was removed." : Details;
            }
            catch (OperationCanceledException)
            {
                Result = null;
                Details = "Test cancelled; temporary file removed";
                status.Text = Details;
            }
            catch (Exception ex)
            {
                Result = false;
                Details = $"Write/read verification failed on {option.Root}: {ex.Message}; temporary file cleanup was attempted";
                status.Text = Details;
            }
            finally
            {
                running = false;
                finished = true;
                canStart = false;
                cancellation?.Dispose();
                cancellation = null;
                SetRunningState(false);
            }
        }

        private void SetRunningState(bool isRunning)
        {
            volumes.Enabled = !isRunning;
            testSize.Enabled = !isRunning;
            start.Enabled = !isRunning && canStart && !finished;
            skipOrCancel.Enabled = true;
            skipOrCancel.Text = isRunning ? "Cancel test" : finished ? "Close" : "Skip test";
        }

        private void SkipOrCancel()
        {
            if (running)
            {
                RequestCancellation();
                return;
            }

            if (!finished) Result = null;
            Close();
        }

        private void RequestCancellation()
        {
            if (cancellation is null) return;
            skipOrCancel.Enabled = false;
            status.Text = "Cancelling... waiting for the current disk operation to finish.";
            cancellation.Cancel();
        }

        private static long GetReserve(long freeBytes) => Math.Max(GiB, (long)(freeBytes * 0.05));

        private sealed record VolumeOption(string Root, DriveType Type)
        {
            public override string ToString()
            {
                try
                {
                    var drive = new DriveInfo(Root);
                    return $"{Root} ({Type}, {drive.TotalSize / (double)GiB:F1} GiB total)";
                }
                catch { return $"{Root} ({Type})"; }
            }
        }
    }
}

internal readonly record struct StorageTestProgress(double Fraction, string Message);

internal readonly record struct StorageVerificationResult(bool Success, long? MismatchOffset);

internal static class StorageCapacityVerifier
{
    private const int ChunkSize = 4 * 1024 * 1024;

    public static StorageVerificationResult Verify(string root, long length, CancellationToken cancellationToken,
        IProgress<StorageTestProgress> progress)
    {
        string path = Path.Combine(root, $"PcCheck.CapacityTest.{Guid.NewGuid():N}.tmp");
        int seed = RandomNumberGenerator.GetInt32(int.MaxValue);
        var generator = new Random(seed);
        var verifier = new Random(seed);
        byte[] writeBuffer = new byte[ChunkSize];
        byte[] readBuffer = new byte[ChunkSize];

        using var stream = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            BufferSize = ChunkSize,
            Options = FileOptions.DeleteOnClose | FileOptions.WriteThrough | FileOptions.SequentialScan
        });

        long completed = 0;
        while (completed < length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = (int)Math.Min(ChunkSize, length - completed);
            generator.NextBytes(writeBuffer.AsSpan(0, count));
            stream.Write(writeBuffer, 0, count);
            completed += count;
            progress.Report(new StorageTestProgress(completed / (double)(length * 2),
                $"Writing test data: {completed / (double)length:P0}"));
        }

        stream.Flush(flushToDisk: true);
        stream.Position = 0;
        completed = 0;
        while (completed < length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int count = (int)Math.Min(ChunkSize, length - completed);
            stream.ReadExactly(readBuffer, 0, count);
            verifier.NextBytes(writeBuffer.AsSpan(0, count));
            for (int i = 0; i < count; i++)
                if (readBuffer[i] != writeBuffer[i])
                    return new StorageVerificationResult(false, completed + i);

            completed += count;
            progress.Report(new StorageTestProgress(0.5 + completed / (double)(length * 2),
                $"Verifying test data: {completed / (double)length:P0}"));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new StorageVerificationResult(true, null);
    }
}
