namespace SPenDigitizer.Hid;

/// <summary>
/// HID report descriptor + report packing for a single-stylus pen digitizer.
///
/// Built to the Microsoft "Supporting usages in digitizer report descriptors" rules
/// (Digitizer page 0x0D, top-level usage Pen 0x02, Stylus logical collection with
/// Tip Switch, Barrel Switch, Invert, Eraser, In Range, X, Y, Tip Pressure).
/// The same layout matches the Android stylus HID reference
/// (https://source.android.com/docs/core/interaction/accessories/stylus), so Android
/// and Linux hosts should also accept it.
///
/// Platform-agnostic on purpose so it can be unit-tested off-device.
/// </summary>
public static class PenReportDescriptor
{
    public const byte ReportId = 0x01;

    /// <summary>Logical range for X and Y.</summary>
    public const ushort LogicalMax = 32767;

    /// <summary>Logical range for tip pressure (12-bit, 4096 levels like the Note 9 S Pen).</summary>
    public const ushort PressureMax = 4095;

    /// <summary>Size of an input report payload, excluding the report ID byte.</summary>
    public const int PayloadLength = 7;

    /// <summary>
    /// Builds the descriptor. Physical size is in hundredths of an inch and should be the
    /// real size of the drawing surface, so hosts can keep the aspect ratio correct.
    /// </summary>
    public static byte[] Build(ushort physicalWidthCentiInch, ushort physicalHeightCentiInch, bool integratedPen = true)
    {
        var d = new List<byte>
        {
            0x05, 0x0D,                         // Usage Page (Digitizer)
            0x09, (byte)(integratedPen ? 0x02 : 0x01), // Usage (Pen) or (Digitizer) for "external pen"
            0xA1, 0x01,                         // Collection (Application)
            0x85, ReportId,                     //   Report ID (1)
            0x09, 0x20,                         //   Usage (Stylus)
            0xA1, 0x00,                         //   Collection (Physical)

            // --- 5 one-bit switches + 3 bits padding = 1 byte ---
            0x09, 0x42,                         //     Usage (Tip Switch)
            0x09, 0x44,                         //     Usage (Barrel Switch)
            0x09, 0x3C,                         //     Usage (Invert)
            0x09, 0x45,                         //     Usage (Eraser)
            0x09, 0x32,                         //     Usage (In Range)
            0x15, 0x00,                         //     Logical Minimum (0)
            0x25, 0x01,                         //     Logical Maximum (1)
            0x75, 0x01,                         //     Report Size (1)
            0x95, 0x05,                         //     Report Count (5)
            0x81, 0x02,                         //     Input (Data,Var,Abs)
            0x95, 0x03,                         //     Report Count (3)
            0x81, 0x03,                         //     Input (Const,Var,Abs) - padding

            // --- X / Y, 16 bit each, with physical units (inches, exponent -2) ---
            0x05, 0x01,                         //     Usage Page (Generic Desktop)
            0x09, 0x30,                         //     Usage (X)
            0x75, 0x10,                         //     Report Size (16)
            0x95, 0x01,                         //     Report Count (1)
            0x55, 0x0E,                         //     Unit Exponent (-2)
            0x65, 0x13,                         //     Unit (English Linear: Inch)
            0x35, 0x00,                         //     Physical Minimum (0)
            0x46, Lo(physicalWidthCentiInch), Hi(physicalWidthCentiInch), // Physical Maximum
            0x26, Lo(LogicalMax), Hi(LogicalMax), //   Logical Maximum (32767)
            0x81, 0x02,                         //     Input (Data,Var,Abs)
            0x09, 0x31,                         //     Usage (Y)
            0x46, Lo(physicalHeightCentiInch), Hi(physicalHeightCentiInch), // Physical Maximum
            0x81, 0x02,                         //     Input (Data,Var,Abs)

            // --- Tip pressure, 16 bit field, 0..4095, no units ---
            0x05, 0x0D,                         //     Usage Page (Digitizer)
            0x09, 0x30,                         //     Usage (Tip Pressure)
            0x55, 0x00,                         //     Unit Exponent (0)
            0x65, 0x00,                         //     Unit (None)
            0x45, 0x00,                         //     Physical Maximum (0)
            0x26, Lo(PressureMax), Hi(PressureMax), // Logical Maximum (4095)
            0x81, 0x02,                         //     Input (Data,Var,Abs)

            0xC0,                               //   End Collection (Physical)
            0xC0,                               // End Collection (Application)
        };
        return d.ToArray();
    }

    /// <summary>
    /// Packs one input report payload (without the report ID byte - Android's
    /// BluetoothHidDevice.sendReport takes the ID as a separate argument).
    /// x, y are normalised 0..1; pressure normalised 0..1.
    /// </summary>
    public static byte[] Pack(in PenState s)
    {
        var buf = new byte[PayloadLength];
        byte flags = 0;
        if (s.Tip) flags |= 1 << 0;
        if (s.Barrel) flags |= 1 << 1;
        if (s.Invert) flags |= 1 << 2;
        if (s.Eraser) flags |= 1 << 3;
        if (s.InRange) flags |= 1 << 4;
        buf[0] = flags;

        ushort x = Scale(s.X, LogicalMax);
        ushort y = Scale(s.Y, LogicalMax);
        ushort p = s.Tip ? Scale(s.Pressure, PressureMax) : (ushort)0;
        buf[1] = Lo(x); buf[2] = Hi(x);
        buf[3] = Lo(y); buf[4] = Hi(y);
        buf[5] = Lo(p); buf[6] = Hi(p);
        return buf;
    }

    static ushort Scale(float v, ushort max)
    {
        if (float.IsNaN(v)) v = 0;
        v = Math.Clamp(v, 0f, 1f);
        return (ushort)MathF.Round(v * max);
    }

    static byte Lo(ushort v) => (byte)(v & 0xFF);
    static byte Hi(ushort v) => (byte)(v >> 8);
}

/// <summary>Current stylus state, coordinates and pressure normalised to 0..1.</summary>
public readonly record struct PenState(
    float X,
    float Y,
    float Pressure,
    bool Tip,
    bool Barrel,
    bool Eraser,
    bool Invert,
    bool InRange)
{
    public static PenState OutOfRange => new(0, 0, 0, false, false, false, false, false);
}
