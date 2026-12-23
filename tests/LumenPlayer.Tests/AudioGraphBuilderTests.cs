using LumenPlayer.Core.Models;
using LumenPlayer.Engine.Mpv;

namespace LumenPlayer.Tests;

public sealed class AudioGraphBuilderTests
{
    private static readonly double[] DefaultFrequencies = EqPresetLibrary.DefaultFrequencies.ToArray();

    [Fact]
    public void Limiter_Has_Full_Ceiling_Up_To_100_Percent()
    {
        Assert.Equal(MpvAudioGraphBuilder.OutputCeiling, MpvAudioGraphBuilder.GetLimiterCeiling(0));
        Assert.Equal(MpvAudioGraphBuilder.OutputCeiling, MpvAudioGraphBuilder.GetLimiterCeiling(100));
    }

    [Fact]
    public void Limiter_Leaves_Headroom_For_Mpv_Boost_At_130_Percent()
    {
        var ceiling = MpvAudioGraphBuilder.GetLimiterCeiling(130);
        var outputPeak = ceiling * Math.Pow(1.3, 3);
        Assert.InRange(ceiling, 0.40, 0.45);
        Assert.True(outputPeak <= 0.951, $"outputPeak={outputPeak}");
    }

    [Fact]
    public void Build_Returns_Null_For_Single_Unity_Track_Without_Eq_Up_To_100_Percent()
    {
        Assert.Null(MpvAudioGraphBuilder.Build([new AudioMixTrack(1, 1.0)]));
        Assert.Null(MpvAudioGraphBuilder.Build([new AudioMixTrack(1, 1.0)], volumePercent: 100));
    }

    [Fact]
    public void Build_Adds_Safe_Limiter_For_High_Volume_On_Single_Unity_Track()
    {
        var graph = MpvAudioGraphBuilder.Build([new AudioMixTrack(1, 1.0)], volumePercent: 130);

        Assert.Equal("[aid1]alimiter=level=false:limit=0.4324:latency=1[ao]", graph);
    }

    [Fact]
    public void Build_Combines_Track_Gain_Eq_And_Limiter_In_One_Graph()
    {
        var gains = new double[EqPresetLibrary.BandCount];
        Array.Fill(gains, 12.0);
        var graph = MpvAudioGraphBuilder.Build(
            [new AudioMixTrack(1, 2.0)],
            eqPreampDb: 12.0,
            eqGains: gains,
            eqFrequencies: DefaultFrequencies,
            volumePercent: 130);

        Assert.NotNull(graph);
        Assert.StartsWith("[aid1]", graph);
        Assert.EndsWith("[ao]", graph);
        Assert.Contains("volume=2", graph);
        Assert.Contains("volume=12dB", graph);
        Assert.Contains("equalizer=f=1000:t=q:w=1.2:g=12", graph);
        Assert.Contains("alimiter=", graph);
        Assert.Contains("limit=0.4324", graph);
        Assert.DoesNotContain(";", graph);
    }

    [Fact]
    public void Build_MultiTrack_Mixes_Then_Applies_Eq_And_Limiter()
    {
        var graph = MpvAudioGraphBuilder.Build(
            [new AudioMixTrack(1, 1.0), new AudioMixTrack(2, 0.5)],
            eqPreampDb: 3.0,
            eqGains: [0, 2, -3, 0, 4, 0, 0, 0, 0, 0],
            eqFrequencies: DefaultFrequencies);

        Assert.NotNull(graph);
        Assert.Contains("[aid1]anull[a0]", graph);
        Assert.Contains("[aid2]volume=0.5[a1]", graph);
        Assert.Contains("[a0][a1]amix=inputs=2:normalize=0:dropout_transition=0,volume=3dB,equalizer=", graph);
        Assert.Contains("alimiter=", graph);
    }

    [Fact]
    public void EqFilterBuilder_Build_Still_Produces_Lavfi_Wrapper()
    {
        var filter = EqFilterBuilder.Build(3.0, [0, 2, -3, 0, 4, 0, 0, 0, 0, 0], DefaultFrequencies);
        Assert.NotNull(filter);
        Assert.StartsWith("lavfi=[", filter);
        Assert.Contains("volume=3dB", filter);
        Assert.Contains("equalizer=f=62.5:t=q:w=1.2:g=2", filter);
        Assert.Contains("equalizer=f=125:t=q:w=1.2:g=-3", filter);
    }
}
