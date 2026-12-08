using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Diagnostics.Core;
using System.Drawing;
using System.Windows.Forms;

namespace Diagnostics.Windows;

public sealed class AudioTest : IDiagnosticTest
{
    public string Name => "Audio Output";
    public int Weight => 1;

    public Task<TestResult> RunAsync() => Task.Run(() =>
    {
        try
        {
            return StaThread.Run(() =>
            {
                using var form = new AudioTestForm();
                form.ShowDialog();
                return form.Result switch
                {
                    true => new TestResult(Name, 100, "User confirmed left, right, and both-channel tones", Weight),
                    false => new TestResult(Name, 0, form.Details, Weight),
                    null => new TestResult(Name, 0, "Audio check skipped or cancelled", Weight, true)
                };
            });
        }
        catch (Exception ex)
        {
            return new TestResult(Name, 0, "Unavailable: " + ex.Message, Weight, true);
        }
    });

    private sealed class AudioTestForm : Form
    {
        private static readonly string[] Channels = { "Left", "Right", "Both" };
        private readonly Label instruction = new()
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12),
            TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly Button play = new() { Text = "Play tone", AutoSize = true };
        private readonly Button heard = new() { Text = "I heard it", AutoSize = true, Enabled = false };
        private readonly Button missed = new() { Text = "I did not hear it", AutoSize = true, Enabled = false };
        private int channelIndex;
        private bool playing;

        public bool? Result { get; private set; }
        public string Details { get; private set; } = "";

        public AudioTestForm()
        {
            Text = "Audio Output Test";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(620, 280);
            MinimumSize = new Size(520, 240);
            AcceptButton = null;
            CancelButton = null;

            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var skip = new Button { Text = "Skip", AutoSize = true };
            play.Click += async (_, _) => await PlayToneAsync();
            heard.Click += (_, _) => ConfirmHeard();
            missed.Click += (_, _) =>
            {
                Details = $"User reported that the {Channels[channelIndex].ToLowerInvariant()} channel tone was not audible";
                Result = false;
                Close();
            };
            skip.Click += (_, _) => { Result = null; Close(); };
            footer.Controls.Add(skip);
            footer.Controls.Add(missed);
            footer.Controls.Add(heard);
            footer.Controls.Add(play);
            Controls.Add(instruction);
            Controls.Add(footer);
            UpdatePhase();
        }

        private async Task PlayToneAsync()
        {
            if (playing) return;
            playing = true;
            play.Enabled = heard.Enabled = missed.Enabled = false;
            instruction.Text = $"Playing the {Channels[channelIndex].ToLowerInvariant()} channel tone...";

            try
            {
                var channel = channelIndex switch
                {
                    0 => AudioTone.Channel.Left,
                    1 => AudioTone.Channel.Right,
                    _ => AudioTone.Channel.Both
                };
                await Task.Run(() => AudioTone.Play(channel));
                if (!IsDisposed)
                {
                    instruction.Text = $"Did you hear the {Channels[channelIndex].ToLowerInvariant()} channel tone? " +
                        "Set your device volume to a comfortable level before replaying.";
                    heard.Enabled = missed.Enabled = true;
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    instruction.Text = "Audio playback failed: " + ex.Message + " You can skip this check.";
            }
            finally
            {
                playing = false;
                if (!IsDisposed) play.Enabled = true;
            }
        }

        private void ConfirmHeard()
        {
            channelIndex++;
            if (channelIndex == Channels.Length)
            {
                Result = true;
                Close();
                return;
            }
            UpdatePhase();
        }

        private void UpdatePhase()
        {
            instruction.Text = $"Phase {channelIndex + 1} of {Channels.Length}: test the {Channels[channelIndex].ToLowerInvariant()} channel. " +
                "Play a short, low-level tone, listen, then confirm whether you heard it.";
            heard.Enabled = missed.Enabled = false;
            play.Enabled = true;
        }
    }
}

internal static class AudioTone
{
    internal enum Channel { Left, Right, Both }

    private const uint SoundMemory = 0x0004;
    private const uint SoundNoDefault = 0x0002;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true, SetLastError = true)]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);

    public static void Play(Channel channel)
    {
        byte[] wave = CreateWave(channel);
        var handle = GCHandle.Alloc(wave, GCHandleType.Pinned);
        try
        {
            if (!PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, SoundMemory | SoundNoDefault))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            handle.Free();
        }
    }

    private static byte[] CreateWave(Channel channel)
    {
        const int sampleRate = 44100;
        const int durationMilliseconds = 600;
        const int channels = 2;
        const int bitsPerSample = 16;
        int frameCount = sampleRate * durationMilliseconds / 1000;
        int dataLength = frameCount * channels * bitsPerSample / 8;

        using var stream = new MemoryStream(44 + dataLength);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataLength);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bitsPerSample / 8);
        writer.Write((short)(channels * bitsPerSample / 8));
        writer.Write((short)bitsPerSample);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataLength);

        const double frequency = 440;
        const double amplitude = 0.12;
        const int fadeFrames = sampleRate / 50;
        for (int i = 0; i < frameCount; i++)
        {
            double fade = Math.Min(1, Math.Min(i / (double)fadeFrames, (frameCount - 1 - i) / (double)fadeFrames));
            short sample = (short)(Math.Sin(2 * Math.PI * frequency * i / sampleRate) * short.MaxValue * amplitude * fade);
            short left = channel is Channel.Left or Channel.Both ? sample : (short)0;
            short right = channel is Channel.Right or Channel.Both ? sample : (short)0;
            writer.Write(left);
            writer.Write(right);
        }

        writer.Flush();
        return stream.ToArray();
    }
}
