using SPenDigitizer.Hid;
using Xunit;

namespace SPenDigitizer.Tests;

public class PenReportDescriptorTests
{
    static readonly byte[] Descriptor = PenReportDescriptor.Build(576, 280);

    /// <summary>Minimal short-item HID parser: returns total Input bits and final collection depth.</summary>
    static (int inputBits, int depth, List<(int page, int usage)> usages) Parse(byte[] d)
    {
        int i = 0, reportSize = 0, reportCount = 0, inputBits = 0, depth = 0, page = 0;
        var usages = new List<(int, int)>();
        while (i < d.Length)
        {
            byte prefix = d[i++];
            int size = (prefix & 0x03) switch { 0 => 0, 1 => 1, 2 => 2, _ => 4 };
            uint data = 0;
            for (int b = 0; b < size; b++) data |= (uint)d[i++] << (8 * b);
            switch (prefix & 0xFC)
            {
                case 0x04: page = (int)data; break;           // Usage Page
                case 0x08: usages.Add((page, (int)data)); break; // Usage
                case 0x74: reportSize = (int)data; break;
                case 0x94: reportCount = (int)data; break;
                case 0x80: inputBits += reportSize * reportCount; break; // Input
                case 0xA0: depth++; break;                    // Collection
                case 0xC0: depth--; break;                    // End Collection
            }
        }
        return (inputBits, depth, usages);
    }

    [Fact]
    public void Collections_are_balanced()
    {
        Assert.Equal(0, Parse(Descriptor).depth);
    }

    [Fact]
    public void Input_report_size_matches_payload()
    {
        Assert.Equal(PenReportDescriptor.PayloadLength * 8, Parse(Descriptor).inputBits);
    }

    [Fact]
    public void Declares_usages_windows_requires_for_a_pen()
    {
        var u = Parse(Descriptor).usages;
        Assert.Equal((0x0D, 0x02), u[0]);       // Digitizer / Pen (top-level)
        Assert.Contains((0x0D, 0x20), u);       // Stylus
        Assert.Contains((0x0D, 0x42), u);       // Tip Switch
        Assert.Contains((0x0D, 0x32), u);       // In Range
        Assert.Contains((0x01, 0x30), u);       // X
        Assert.Contains((0x01, 0x31), u);       // Y
        Assert.Contains((0x0D, 0x30), u);       // Tip Pressure
    }

    [Fact]
    public void External_pen_variant_uses_digitizer_usage()
    {
        var u = Parse(PenReportDescriptor.Build(576, 280, integratedPen: false)).usages;
        Assert.Equal((0x0D, 0x01), u[0]);
    }

    [Fact]
    public void Pack_encodes_little_endian_fields()
    {
        var p = PenReportDescriptor.Pack(new PenState(1f, 0.5f, 1f, Tip: true, Barrel: true, Eraser: false, Invert: false, InRange: true));
        Assert.Equal(PenReportDescriptor.PayloadLength, p.Length);
        Assert.Equal(0b0001_0011, p[0]);                       // tip | barrel | in range
        Assert.Equal(32767, p[1] | p[2] << 8);
        Assert.Equal(16384, p[3] | p[4] << 8);
        Assert.Equal(4095, p[5] | p[6] << 8);
    }

    [Fact]
    public void Pack_zeroes_pressure_when_hovering_and_clamps()
    {
        var p = PenReportDescriptor.Pack(new PenState(-1f, 2f, 0.8f, Tip: false, Barrel: false, Eraser: false, Invert: false, InRange: true));
        Assert.Equal(0b0001_0000, p[0]);
        Assert.Equal(0, p[1] | p[2] << 8);
        Assert.Equal(32767, p[3] | p[4] << 8);
        Assert.Equal(0, p[5] | p[6] << 8);
    }
}
