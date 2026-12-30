using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace QRCodeMaker.Windows;

/// <summary>The color window that comes with Windows.</summary>
public static class ColorPicker
{
    private const int StartWithColor = 0x1, FullyOpen = 0x2, AnyColor = 0x100;
    private static readonly int[] Saved = [.. Enumerable.Repeat(0xFFFFFF, 16)];

    /// <summary>Returns the picked color, or null when the window was cancelled.</summary>
    public static Color? Pick(Window owner, Color current)
    {
        var saved = GCHandle.Alloc(Saved, GCHandleType.Pinned);
        try
        {
            var request = new Request
            {
                Size = Marshal.SizeOf<Request>(),
                Owner = new WindowInteropHelper(owner).Handle,
                Color = current.R | current.G << 8 | current.B << 16,
                SavedColors = saved.AddrOfPinnedObject(),
                Flags = StartWithColor | FullyOpen | AnyColor,
            };
            return ChooseColor(ref request) ? Color.FromRgb((byte)request.Color, (byte)(request.Color >> 8), (byte)(request.Color >> 16)) : null;
        }
        finally
        {
            saved.Free();
        }
    }

    [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChooseColor(ref Request request);

    [StructLayout(LayoutKind.Sequential)]
    private struct Request
    {
        public int Size;
        public IntPtr Owner;
        public IntPtr Instance;
        public int Color;
        public IntPtr SavedColors;
        public int Flags;
        public IntPtr Data;
        public IntPtr Hook;
        public IntPtr Template;
    }
}
