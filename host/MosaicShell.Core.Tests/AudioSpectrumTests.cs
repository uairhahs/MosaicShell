using System.Runtime.InteropServices;
using FluentAssertions;
using MosaicShell.Core.Modules.Pulse;
using MosaicShell.Core.Services;
using MosaicShell.Core.Settings;
#if WINDOWS
using System.Reflection;
using NAudio.Wave;
#endif

namespace MosaicShell.Core.Tests
{
    /// <summary>What Pulse's bars show for known sounds: where a tone lands, how loud it reads, how it falls.</summary>
    public class AudioSpectrumTests
    {
        private const int Rate = 48000;
        private const int Bands = 30;

        private static AudioSpectrum Tone(double hz, double amplitude = 1)
        {
            float[] samples = new float[AudioSpectrum.Size];
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / Rate));
            }

            AudioSpectrum spectrum = new();
            spectrum.Analyze(samples);
            return spectrum;
        }

        private static PulseSettings Raw(int sensitivity = 50, int fallMs = 0, int smoothing = 0)
        {
            return new PulseSettings { Sensitivity = sensitivity, FallMs = fallMs, Smoothing = smoothing };
        }

        private static List<double> LevelsOf(AudioSpectrum spectrum, PulseSettings settings, int bands = Bands)
        {
            PulseLevels levels = new(bands);
            levels.Update(spectrum, Rate, settings, 33);
            return [.. levels.Values];
        }

        [Theory]
        [InlineData(1000)]
        [InlineData(1005.3)]
        [InlineData(200)]
        public void A_full_scale_tone_has_a_power_of_one(double hz)
        {
            _ = Tone(hz).Power(hz - 60, hz + 60, Rate).Should().BeApproximately(1, 0.02);
        }

        [Theory]
        [InlineData(40)]
        [InlineData(440)]
        [InlineData(10000)]
        public void A_tone_lights_the_bar_of_its_own_frequency(double hz)
        {
            List<double> levels = LevelsOf(Tone(hz), Raw());

            int expected = (int)(Math.Log(hz / PulseLevels.LowestHz) / Math.Log(PulseLevels.HighestHz / PulseLevels.LowestHz) * Bands);
            _ = levels.IndexOf(levels.Max()).Should().BeInRange(expected - 1, expected + 1);
            _ = levels[^1].Should().Be(hz > 9000 ? levels[^1] : 0, "a low tone says nothing about the treble");
        }

        [Fact]
        public void Bass_and_treble_move_different_bars()
        {
            List<double> bass = LevelsOf(Tone(60), Raw());
            List<double> treble = LevelsOf(Tone(8000), Raw());

            _ = bass[..10].Max().Should().BeGreaterThan(0.5);
            _ = bass[20..].Max().Should().Be(0);
            _ = treble[..15].Max().Should().Be(0);
            _ = treble[20..].Max().Should().BeGreaterThan(0.5);
        }

        [Fact]
        public void Silence_is_empty_bars()
        {
            AudioSpectrum spectrum = new();
            spectrum.Analyze(new float[AudioSpectrum.Size]);

            _ = LevelsOf(spectrum, Raw(sensitivity: 100)).Should().OnlyContain(l => l == 0);
        }

        [Fact]
        public void More_sensitivity_makes_quiet_sound_taller()
        {
            AudioSpectrum quiet = Tone(1000, amplitude: 0.02);

            double low = LevelsOf(quiet, Raw(sensitivity: 30)).Max();
            double middle = LevelsOf(quiet, Raw(sensitivity: 50)).Max();
            double high = LevelsOf(quiet, Raw(sensitivity: 70)).Max();

            _ = middle.Should().BeGreaterThan(low);
            _ = high.Should().BeGreaterThan(middle);
        }

        [Fact]
        public void Bars_rise_at_once_and_fall_over_the_chosen_time()
        {
            PulseLevels levels = new(Bands);
            AudioSpectrum silence = new();
            silence.Analyze(new float[AudioSpectrum.Size]);
            PulseSettings settings = Raw(fallMs: 100);

            levels.Update(Tone(1000), Rate, settings, 33);
            double top = levels.Values.Max();
            levels.Update(silence, Rate, settings, 100);

            _ = top.Should().BeGreaterThan(0.9);
            _ = levels.Values.Max().Should().BeApproximately(top * Math.Exp(-1), 0.001);
        }

        [Fact]
        public void Bars_come_to_rest_soon_after_the_sound_stops()
        {
            PulseLevels levels = new(Bands);
            AudioSpectrum silence = new();
            silence.Analyze(new float[AudioSpectrum.Size]);
            PulseSettings settings = Raw(fallMs: 100);

            levels.Update(Tone(1000), Rate, settings, 33);
            for (int elapsed = 0; elapsed < 1000; elapsed += 33)
            {
                levels.Update(silence, Rate, settings, 33);
            }

            _ = levels.Values.Should().OnlyContain(l => l == 0, "the widget draws for as long as a bar is above zero");
        }

        [Fact]
        public void Smoothing_spreads_a_bar_over_its_neighbours()
        {
            List<double> sharp = LevelsOf(Tone(1000), Raw());
            List<double> smooth = LevelsOf(Tone(1000), Raw(smoothing: 3));

            _ = smooth.Max().Should().BeLessThan(sharp.Max());
            _ = smooth.Count(l => l > 0).Should().BeGreaterThan(sharp.Count(l => l > 0));
        }

        [Fact]
        public void The_window_mixes_channels_and_keeps_the_newest_samples_in_order()
        {
            AudioSampleWindow window = new();
            window.Append(MemoryMarshal.AsBytes<float>([1f, 0f, 0.5f, 0.5f, -1f, 1f, 0.25f, 0.75f]), channels: 2);

            float[] latest = new float[3];
            window.CopyTo(latest);

            _ = latest.Should().Equal(0.5f, 0f, 0.5f);
        }

        [Fact]
        public void Stereo_sound_on_a_surround_output_is_as_loud_as_on_a_stereo_one()
        {
            AudioSampleWindow window = new();
            window.Append(MemoryMarshal.AsBytes<float>([0.5f, 0.5f, 0f, 0f, 0f, 0f, 0f, 0f]), channels: 8);

            float[] latest = new float[1];
            window.CopyTo(latest);

            _ = latest.Should().Equal(0.5f);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-24.4f)]
        [InlineData(-48.3f)]
        public void Sound_recorded_after_the_volume_reads_as_loud_as_it_was_played(float volumeDb)
        {
            float recorded = 0.3333f * MathF.Pow(10, volumeDb / 20);
            AudioSampleWindow window = new();
            window.Append(
                MemoryMarshal.AsBytes<float>([recorded, recorded]), channels: 2, LoopbackGain.For(volumeDb, volumeInHardware: false));

            float[] latest = new float[1];
            window.CopyTo(latest);

            _ = latest[0].Should().BeApproximately(0.3333f, 0.0001f);
        }

        [Fact]
        public void A_volume_the_device_applies_itself_is_not_made_up_for()
        {
            _ = LoopbackGain.For(-48.3f, volumeInHardware: true).Should().Be(1f);
        }

        [Theory]
        [InlineData(6f, 1f)]
        [InlineData(float.NegativeInfinity, 63095.734f)]
        [InlineData(float.NaN, 1f)]
        public void The_gain_stays_within_bounds_whatever_volume_is_reported(float volumeDb, float gain)
        {
            _ = LoopbackGain.For(volumeDb, volumeInHardware: false).Should().BeApproximately(gain, 0.1f);
        }

        [Fact]
        public void A_recorder_that_stops_sending_reads_as_silence()
        {
            ManualClock clock = new();
            AudioSampleWindow window = new(clock);
            window.Append(MemoryMarshal.AsBytes<float>([1f, 1f]), channels: 1);
            float[] latest = new float[2];

            window.CopyTo(latest);
            _ = latest.Should().Equal(1f, 1f);

            clock.Now += AudioSampleWindow.SilentAfter + TimeSpan.FromMilliseconds(1);
            window.CopyTo(latest);
            _ = latest.Should().Equal(0f, 0f);
        }

        private sealed class ManualClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

            public override DateTimeOffset GetUtcNow()
            {
                return Now;
            }
        }

#if WINDOWS
        [Fact]
        public void WindowsAudioLevelService_capture_field_is_WasapiRecorder()
        {
            FieldInfo field = typeof(WindowsAudioLevelService)
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Single(f => f.Name == "_capture");

            _ = field.FieldType.Should().Be(typeof(WasapiRecorder), "NAudio 3 deprecates WasapiLoopbackCapture");
        }
#endif
    }
}
