using System.Buffers.Binary;
using System.Text;
using Jellyfin.Plugin.CaptainsWheel.Spins.Rendering;
using Xunit;

namespace Jellyfin.Plugin.CaptainsWheel.Tests.Spins.Rendering;

public class SpinSoundTests
{
    [Fact]
    public void CreateWav_HasAConsistentHeaderAndTheLengthOfTheVideo()
    {
        const int HeaderSize = 44;
        const int BytesPerSecond = 48000 * 2;

        var wav = SpinSound.CreateWav(80.25);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(wav.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));
        Assert.Equal(wav.Length - HeaderSize, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40)));
        Assert.Equal((int)(SpinMotion.TotalSeconds * BytesPerSecond), wav.Length - HeaderSize);
    }
}
