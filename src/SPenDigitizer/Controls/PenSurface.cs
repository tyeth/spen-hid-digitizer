namespace SPenDigitizer.Controls;

/// <summary>
/// Full-area stylus input surface. On Android it is backed by a native View
/// (Droid.PenInputView) so we get raw MotionEvents with pressure, hover and
/// button state - a WebView/Blazor surface adds latency and Samsung's pressure
/// reporting through PointerEvents is unreliable.
/// </summary>
public class PenSurface : View
{
}
