using Android.Content;
using Android.Graphics;
using Android.Views;
using SPenDigitizer.Hid;
using SPenDigitizer.Services;
using AView = Android.Views.View;
using Paint = Android.Graphics.Paint;
using Color = Android.Graphics.Color;
using Canvas = Android.Graphics.Canvas;

namespace SPenDigitizer.Droid;

/// <summary>
/// Native view that reads S Pen MotionEvents (touch + hover) and forwards them
/// as normalised PenState to the HID service. Finger touches are ignored
/// (palm rejection for free).
/// </summary>
public class PenInputView : AView
{
    readonly IPenHidService _hid;
    readonly Paint _hoverPaint = new() { Color = Color.Argb(160, 120, 180, 255), StrokeWidth = 2f };
    readonly Paint _tipPaint = new() { Color = Color.Argb(220, 255, 170, 60), AntiAlias = true };
    readonly Paint _textPaint = new() { Color = Color.Argb(140, 255, 255, 255), TextSize = 28f, AntiAlias = true };

    float _px = -1, _py = -1, _pressure;
    bool _tip, _inRange;
    long _events;

    public PenInputView(Context context, IPenHidService hid) : base(context)
    {
        _hid = hid;
        _hoverPaint.SetStyle(Paint.Style.Stroke);
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e is null) return false;
        int i = FindStylusPointer(e);
        if (i < 0) return true; // swallow finger/palm

        var action = e.ActionMasked;
        if (action == MotionEventActions.Down)
            RequestUnbufferedDispatch(e); // lower latency, API 21+

        switch (action)
        {
            case MotionEventActions.Down:
            case MotionEventActions.PointerDown:
            case MotionEventActions.Move:
                Emit(e, i, tip: true, inRange: true);
                break;
            case MotionEventActions.Up:
            case MotionEventActions.PointerUp:
                Emit(e, i, tip: false, inRange: true); // still hovering; hover events follow
                break;
            case MotionEventActions.Cancel:
                Emit(e, i, tip: false, inRange: false);
                break;
        }
        return true;
    }

    public override bool OnGenericMotionEvent(MotionEvent? e)
    {
        if (e is null) return false;
        int i = FindStylusPointer(e);
        if (i < 0) return base.OnGenericMotionEvent(e);

        switch (e.ActionMasked)
        {
            case MotionEventActions.HoverEnter:
            case MotionEventActions.HoverMove:
                Emit(e, i, tip: false, inRange: true);
                return true;
            case MotionEventActions.HoverExit:
                Emit(e, i, tip: false, inRange: false);
                return true;
        }
        return base.OnGenericMotionEvent(e);
    }

    static int FindStylusPointer(MotionEvent e)
    {
        for (int i = 0; i < e.PointerCount; i++)
        {
            var t = e.GetToolType(i);
            // Unknown: injected events (adb "input stylus" on Android <= 10). Fingers report Finger.
            if (t == MotionEventToolType.Stylus || t == MotionEventToolType.Eraser || t == MotionEventToolType.Unknown)
                return i;
        }
        return -1;
    }

    void Emit(MotionEvent e, int i, bool tip, bool inRange)
    {
        if (Width <= 0 || Height <= 0) return;

        float x = e.GetX(i), y = e.GetY(i);
        float pressure = tip ? e.GetPressure(i) : 0f;

        // Samsung S Pen side button: newer firmware reports StylusPrimary, older reports Secondary.
        var buttons = e.ButtonState;
        bool barrel = (buttons & (MotionEventButtonState.StylusPrimary | MotionEventButtonState.Secondary)) != 0;
        bool eraserTool = e.GetToolType(i) == MotionEventToolType.Eraser;

        var state = new PenState(
            X: x / Width,
            Y: y / Height,
            Pressure: pressure,
            Tip: tip && !eraserTool,
            Barrel: barrel,
            Eraser: tip && eraserTool,
            Invert: inRange && eraserTool,
            InRange: inRange);

        if (++_events % 50 == 1)
            Android.Util.Log.Debug("SPenDigitizer", $"input #{_events} {e.ActionMasked} tool={e.GetToolType(i)} src={e.Source} {state}");
        _hid.Submit(state);

        _px = x; _py = y; _pressure = pressure; _tip = tip; _inRange = inRange;
        PostInvalidateOnAnimation();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        canvas.DrawText(_hid.Status, 16, Height - 16, _textPaint);
        if (!_inRange || _px < 0) return;

        canvas.DrawLine(_px - 30, _py, _px + 30, _py, _hoverPaint);
        canvas.DrawLine(_px, _py - 30, _px, _py + 30, _hoverPaint);
        if (_tip)
            canvas.DrawCircle(_px, _py, 4 + 24 * _pressure, _tipPaint);
    }
}
