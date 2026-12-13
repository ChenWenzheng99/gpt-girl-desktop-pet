using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private enum ScreenEdge { Left, Top, Right, Bottom }
    private enum EdgeDockPhase { None, Returning, Tucking, Tucked, Jumping }

    private const double EdgeReturnSeconds = 0.42;
    private const double CrouchSeconds = 0.48;
    private const double StepSeconds = 0.69;
    private const double BarSeconds = 0.84;
    private static readonly Rect EdgeHeadArt = new Rect(31, 4, 310, 263);
    private static readonly Rect EdgeHandArt = new Rect(90, 356, 33, 28);

    private readonly Stopwatch edgeClock = new Stopwatch();
    private readonly Stopwatch edgeReturnClock = new Stopwatch();
    private readonly Canvas edgeLayer = new Canvas { Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly Canvas edgeGrips = new Canvas { IsHitTestVisible = false };
    private readonly Image edgeBody = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false };
    private readonly Rectangle edgeFace = new Rectangle { Cursor = Cursors.Hand, Fill = Brushes.Transparent };
    private readonly Rectangle edgeHandOne = new Rectangle { IsHitTestVisible = false };
    private readonly Rectangle edgeHandTwo = new Rectangle { IsHitTestVisible = false };
    private readonly RotateTransform edgeBodyTurn = new RotateTransform();
    private readonly TranslateTransform edgeBodyMove = new TranslateTransform();
    private readonly TranslateTransform edgeGripMove = new TranslateTransform();
    private readonly TranslateTransform edgeSecondGripMove = new TranslateTransform();
    private DispatcherTimer edgeTimer, edgeReturnTimer;
    private BitmapSource[] crouchFrames, rightSupportFrames;
    private Rect normalEdgeArt;
    private Point? edgeDockAnchor;
    private NativePoint edgeWakePointer;
    private bool edgeWakePointerKnown, edgePreviewUsed;
    private Point edgeTravelStart, edgeTravelEnd;
    private NativeRectangle edgeTravelWork;
    private double edgeTravelSeconds;
    private ScreenEdge dockedSide;
    private EdgeDockPhase edgePhase;
    private Vector edgeStartOffset, edgeTuckOffset, edgeInward;
    private NativePoint edgeParkPointer;
    private bool edgeHoverNeedsMotion;
    private double petOpacity, dockedAngle;

    private bool EdgeDockActive { get { return edgePhase != EdgeDockPhase.None; } }

    private void InitializeEdgeDock()
    {
        edgeBody.Source = standing;
        edgeBody.RenderTransform = Combine(edgeBodyTurn, edgeBodyMove);
        edgeFace.RenderTransformOrigin = new Point(0.5, 0.5);
        var handBrush = EdgeArtBrush(EdgeHandArt,
            "M 91,373 Q 91,368 97,363 Q 104,356 112,357 L 122,366 Q 117,375 109,381 " +
            "Q 104,384 100,382 L 94,379 Z");
        edgeHandOne.Fill = edgeHandTwo.Fill = handBrush;
        RenderOptions.SetBitmapScalingMode(edgeLayer, BitmapScalingMode.HighQuality);
        edgeLayer.Children.Add(edgeBody);
        edgeLayer.Children.Add(edgeFace);
        edgeGrips.Children.Add(edgeHandOne);
        edgeGrips.Children.Add(edgeHandTwo);
        edgeLayer.Children.Add(edgeGrips);
        stage.Children.Add(edgeLayer);
        UpdateEdgeDockLanguage();

        edgeFace.MouseEnter += (_, __) =>
        {
            if (edgePhase == EdgeDockPhase.Tucked && HasMovedSinceParking())
                JumpFromEdge();
        };
        edgeFace.MouseLeave += (_, __) =>
        {
            if (edgePhase == EdgeDockPhase.Tucked && HasMovedSinceParking())
                edgeHoverNeedsMotion = false;
        };
        edgeFace.MouseLeftButtonDown += (_, e) =>
        {
            if (edgePhase != EdgeDockPhase.Tucked) return;
            e.Handled = true;
            JumpFromEdge();
        };

        edgeTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        edgeTimer.Tick += (_, __) => TickEdgeDock();
        edgeReturnTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
        edgeReturnTimer.Tick += (_, __) => CheckEdgeReturn();
        Closed += (_, __) =>
        {
            edgeTimer.Stop();
            edgeReturnTimer.Stop();
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDockDisplayChanged;
        Closed += (_, __) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDockDisplayChanged;
    }

    private void UpdateEdgeDockLanguage()
    {
        AutomationProperties.SetName(edgeFace, UiText.T("移到脑袋上，叫出桌宠"));
    }

    private DrawingBrush EdgeArtBrush(Rect bounds, string outline)
    {
        var drawing = new DrawingGroup { ClipGeometry = Geometry.Parse(outline) };
        drawing.Children.Add(new ImageDrawing(standing, new Rect(0, 0, standing.PixelWidth, standing.PixelHeight)));
        var brush = new DrawingBrush(drawing)
        {
            Viewbox = bounds, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill
        };
        brush.Freeze();
        return brush;
    }

    private bool TryDockAfterDrag()
    {
        NativePoint pointer;
        if (!GetCursorPos(out pointer)) return false;

        var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
        if (!GetMonitorInfo(MonitorFromPoint(pointer, 2), ref monitor)) return false;

        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        NativeRectangle window;
        if (source == null || source.CompositionTarget == null || !GetWindowRect(handle, out window))
            return false;

        var pixelsToDips = source.CompositionTarget.TransformFromDevice;
        var artwork = EdgeArtworkBounds();
        double scale = displayedSize / 100.0;
        double scaleX = scale / pixelsToDips.M11, scaleY = scale / pixelsToDips.M22;
        var screenArt = new Rect(window.Left + artwork.Left * scaleX, window.Top + artwork.Top * scaleY,
            artwork.Width * scaleX, artwork.Height * scaleY);
        ScreenEdge side;
        if (!TryFindScreenEdge(screenArt, monitor.Monitor, out side)) return false;

        return DockAtEdge(side, monitor.Work, window, handle, pixelsToDips);
    }

    private static bool TryFindScreenEdge(Rect artwork, NativeRectangle screen, out ScreenEdge side)
    {
        // At a corner, prefer the edge with more of the character beyond it.
        double left = (screen.Left - artwork.Left) / artwork.Width;
        double right = (artwork.Right - screen.Right) / artwork.Width;
        double top = (screen.Top - artwork.Top) / artwork.Height;
        double bottom = (artwork.Bottom - screen.Bottom) / artwork.Height;
        double outside = Math.Max(Math.Max(left, right), Math.Max(top, bottom));
        side = outside == left ? ScreenEdge.Left : outside == right ? ScreenEdge.Right :
            outside == top ? ScreenEdge.Top : ScreenEdge.Bottom;
        return outside >= 0.5;
    }

    private bool DockAtEdge(ScreenEdge side, NativeRectangle work, NativeRectangle window, IntPtr handle,
        Matrix pixelsToDips, Point? anchor = null)
    {
        int width = window.Right - window.Left, height = window.Bottom - window.Top;
        if (width > work.Right - work.Left || height > work.Bottom - work.Top) return false;

        Point target = EdgeWindowOrigin(side, work, width, height, anchor ?? new Point(window.Left, window.Top));
        if (!SetWindowPos(handle, IntPtr.Zero, (int)target.X, (int)target.Y, 0, 0, KeepSizeOrderAndActivation))
            return false;

        ClearHover();
        StandStill();
        ClearMailPose(false);
        reminderBusyPopup.IsOpen = false;
        dockedSide = side;
        edgeDockAnchor = target;
        edgeReturnTimer.Stop();
        edgeReturnClock.Reset();
        edgeStartOffset = pixelsToDips.Transform(new Point(window.Left, window.Top) - target) / (displayedSize / 100.0);
        LayoutEdgePose();
        edgePhase = EdgeDockPhase.Tucking;
        petButton.IsHitTestVisible = false;
        stage.ClipToBounds = true;
        edgeLayer.Visibility = Visibility.Visible;
        DrawEdgeTransition(0);
        edgeClock.Restart();
        edgeTimer.Start();
        return true;
    }

    private static Point EdgeWindowOrigin(ScreenEdge side, NativeRectangle work, int width, int height, Point anchor)
    {
        double left = Math.Max(work.Left, Math.Min(work.Right - width, anchor.X));
        double top = Math.Max(work.Top, Math.Min(work.Bottom - height, anchor.Y));
        if (side == ScreenEdge.Left) left = work.Left;
        if (side == ScreenEdge.Right) left = work.Right - width;
        if (side == ScreenEdge.Top) top = work.Top;
        if (side == ScreenEdge.Bottom) top = work.Bottom - height;
        return new Point(left, top);
    }

    private Rect EdgeArtworkBounds()
    {
        double scale = Math.Min(spriteViewport.ActualWidth / standing.PixelWidth,
            spriteViewport.ActualHeight / standing.PixelHeight);
        double width = standing.PixelWidth * scale, height = standing.PixelHeight * scale;
        Point origin = spriteViewport.TranslatePoint(new Point(), stage);
        origin.Offset((spriteViewport.ActualWidth - width) / 2, (spriteViewport.ActualHeight - height) / 2);
        return new Rect(origin, new Size(width, height));
    }

    private void LayoutEdgePose()
    {
        var art = normalEdgeArt = EdgeArtworkBounds();
        double scale = art.Width / standing.PixelWidth;
        Point head = art.Location + new Vector((EdgeHeadArt.Left + EdgeHeadArt.Width / 2) * scale,
            (EdgeHeadArt.Top + EdgeHeadArt.Height / 2) * scale);
        edgeBody.Width = art.Width;
        edgeBody.Height = art.Height;
        Canvas.SetLeft(edgeBody, art.Left);
        Canvas.SetTop(edgeBody, art.Top);
        edgeBodyTurn.CenterX = head.X - art.Left;
        edgeBodyTurn.CenterY = head.Y - art.Top;
        edgeFace.Width = EdgeHeadArt.Width * scale;
        edgeFace.Height = EdgeHeadArt.Height * scale;
        bool quarterTurn = dockedSide == ScreenEdge.Left || dockedSide == ScreenEdge.Right;
        double width = quarterTurn ? edgeFace.Height : edgeFace.Width;
        double height = quarterTurn ? edgeFace.Width : edgeFace.Height;
        double x = head.X - width / 2, y = head.Y - height / 2;
        // Align the sprite's neck with the window boundary. The window clips the rest of the body.
        switch (dockedSide)
        {
            case ScreenEdge.Left:
                x = 0;
                edgeInward = new Vector(1, 0);
                dockedAngle = 90;
                break;
            case ScreenEdge.Top:
                y = 0;
                edgeInward = new Vector(0, 1);
                dockedAngle = 180;
                break;
            case ScreenEdge.Right:
                x = BaseWidth - width;
                edgeInward = new Vector(-1, 0);
                dockedAngle = -90;
                break;
            default:
                y = BaseHeight - height;
                edgeInward = new Vector(0, -1);
                dockedAngle = 0;
                break;
        }
        Point center = new Point(x + width / 2, y + height / 2);
        edgeTuckOffset = center - head;
        Canvas.SetLeft(edgeFace, center.X - edgeFace.Width / 2);
        Canvas.SetTop(edgeFace, center.Y - edgeFace.Height / 2);
        edgeFace.RenderTransform = new RotateTransform(dockedAngle);
        LayoutEdgeHands(x, y, width, height);
    }

    private void LayoutEdgeHands(double x, double y, double width, double height)
    {
        const double handWidth = 15, handHeight = 12;
        bool vertical = edgeInward.X != 0;
        if (vertical)
        {
            bool left = dockedSide == ScreenEdge.Left;
            double edge = left ? 0 : BaseWidth - handHeight;
            double turn = left ? 90 : -90;
            PlaceEdgeArt(edgeHandOne, edge, y + height * 0.35, handHeight, handWidth, turn, edgeGripMove);
            PlaceEdgeArt(edgeHandTwo, edge, y + height * 0.74, handHeight, handWidth, turn, edgeSecondGripMove, true);
            return;
        }
        double row = dockedSide == ScreenEdge.Top ? 0 : BaseHeight - handHeight;
        double angle = dockedSide == ScreenEdge.Bottom ? 180 : 0;
        PlaceEdgeArt(edgeHandOne, x + width * 0.18, row, handWidth, handHeight, angle, edgeGripMove);
        PlaceEdgeArt(edgeHandTwo, x + width * 0.82 - handWidth, row, handWidth, handHeight, angle, edgeSecondGripMove, true);
    }

    private static void PlaceEdgeArt(Rectangle image, double x, double y, double width, double height,
        double angle, TranslateTransform move, bool mirror = false)
    {
        bool quarterTurn = Math.Abs(angle) == 90;
        image.Width = quarterTurn ? height : width;
        image.Height = quarterTurn ? width : height;
        Canvas.SetLeft(image, x + (width - image.Width) / 2);
        Canvas.SetTop(image, y + (height - image.Height) / 2);
        image.RenderTransformOrigin = new Point(0.5, 0.5);
        image.RenderTransform = Combine(new ScaleTransform(mirror ? -1 : 1, 1), new RotateTransform(angle), move);
    }

    private void JumpFromEdge()
    {
        edgeWakePointerKnown = GetCursorPos(out edgeWakePointer);
        edgePhase = EdgeDockPhase.Jumping;
        edgeLayer.IsHitTestVisible = false;
        edgeClock.Restart();
        edgeTimer.Start();
    }

    private void TickEdgeDock()
    {
        if (edgePhase == EdgeDockPhase.Returning)
        {
            MoveBackToEdge();
            return;
        }

        double duration = dockedSide == ScreenEdge.Bottom ? CrouchSeconds :
            dockedSide == ScreenEdge.Top ? BarSeconds : StepSeconds;
        double progress = Math.Min(1, edgeClock.Elapsed.TotalSeconds / duration);
        DrawEdgeTransition(progress);
        if (progress < 1) return;
        if (edgePhase == EdgeDockPhase.Jumping)
        {
            FinishEdgePreview(false);
            return;
        }
        // Enabling hit testing can raise MouseEnter even when the cursor has stayed put.
        edgeHoverNeedsMotion = GetCursorPos(out edgeParkPointer);
        edgePhase = EdgeDockPhase.Tucked;
        edgeLayer.IsHitTestVisible = true;
        edgeTimer.Stop();
    }

    private bool HasMovedSinceParking()
    {
        NativePoint pointer;
        return !edgeHoverNeedsMotion || GetCursorPos(out pointer) &&
            (pointer.X != edgeParkPointer.X || pointer.Y != edgeParkPointer.Y);
    }

    private void DrawEdgeTransition(double progress)
    {
        bool returning = edgePhase == EdgeDockPhase.Tucking;
        double tuck = returning ? progress : 1 - progress;
        Vector free = returning ? edgeStartOffset : new Vector();
        Vector position;
        double angle, firstGrip, secondGrip;

        if (dockedSide == ScreenEdge.Bottom)
        {
            // Keep the face the same size as the legs and skirt fold under it.
            double knees = Ease(tuck / 0.64);
            if (crouchFrames == null) crouchFrames = MakeCrouchFrames();
            SetEdgeFrame(crouchFrames, knees);
            double drop = Ease(tuck) * 0.79 + knees * 0.21;
            position = free + (edgeTuckOffset - free) * drop;
            angle = 0;
            firstGrip = secondGrip = Ease((tuck - 0.70) / 0.30);
        }
        else if (dockedSide == ScreenEdge.Top)
        {
            // Reach with both hands, hang briefly, then pull the legs up past the bar.
            const double hangEnd = 0.45;
            double reach = Ease(tuck / 0.31);
            double pull = Ease((tuck - hangEnd) / (1 - hangEnd));
            double release = Ease((tuck - 0.58) / 0.42);
            double handsY = 53 * normalEdgeArt.Height / standing.PixelHeight;
            var bar = new Vector(0, -normalEdgeArt.Top - handsY);
            angle = dockedAngle * pull;
            Vector pullUp = AroundGrip(bar, new Point(edgeBodyTurn.CenterX, handsY), angle);
            position = free + (pullUp - free) * reach + (edgeTuckOffset - pullUp) * release;
            SetEdgeFrame(boardFrames, reach * (1 - Ease((tuck - 0.69) / 0.31)));
            firstGrip = secondGrip = Ease((tuck - 0.65) / 0.28);
        }
        else
        {
            // Plant the near hand first, lift the hips, then swing the legs across the edge.
            bool left = dockedSide == ScreenEdge.Left;
            var frames = SideSupportFrames(left);
            double reach = Ease(tuck / 0.33);
            double step = Ease((tuck - 0.31) / 0.66);
            double release = Ease((tuck - 0.55) / 0.45);
            double arm = reach * (1 - Ease((tuck - 0.70) / 0.30));
            double wristX = (left ? 46 : standing.PixelWidth - 46) * normalEdgeArt.Width / standing.PixelWidth;
            double wristY = 54 * normalEdgeArt.Height / standing.PixelHeight;
            var brace = new Vector((left ? 3 : BaseWidth - 3) - normalEdgeArt.Left - wristX, 0);
            angle = dockedAngle * step;
            Vector swing = AroundGrip(brace, new Point(wristX, wristY), angle);
            position = free + (swing - free) * reach + (edgeTuckOffset - swing) * release;
            SetEdgeFrame(frames, arm);
            firstGrip = Ease((tuck - 0.66) / 0.27);
            secondGrip = Ease((tuck - 0.86) / 0.14);
        }

        if (dockedAngle != 0)
        {
            double needed = EdgeFaceHalfExtent(angle) - EdgeFaceHalfExtent(dockedAngle);
            double inset = Vector.Multiply(position - edgeTuckOffset, edgeInward);
            // Let the face emerge from the edge as the grip is established.
            position += edgeInward * (Math.Max(0, needed - inset) * Ease((tuck - 0.68) / 0.32));
        }

        edgeBodyTurn.Angle = angle;
        edgeBodyMove.X = position.X;
        edgeBodyMove.Y = position.Y;
        MoveGrip(edgeGripMove, firstGrip);
        MoveGrip(edgeSecondGripMove, secondGrip);
        edgeLayer.Opacity = petOpacity;
        spriteViewport.Opacity = 0;
        shadow.Opacity = returning ? 0 : petOpacity * Ease((progress - 0.70) / 0.30);
    }

    private Vector AroundGrip(Vector position, Point grip, double angle)
    {
        Vector radius = grip - new Point(edgeBodyTurn.CenterX, edgeBodyTurn.CenterY);
        double radians = angle * Math.PI / 180;
        double cosine = Math.Cos(radians), sine = Math.Sin(radians);
        var turned = new Vector(radius.X * cosine - radius.Y * sine, radius.X * sine + radius.Y * cosine);
        return position + radius - turned;
    }

    private void MoveGrip(TranslateTransform transform, double grip)
    {
        transform.X = -edgeInward.X * 16 * (1 - grip);
        transform.Y = -edgeInward.Y * 16 * (1 - grip);
    }

    private BitmapSource[] SideSupportFrames(bool left)
    {
        if (left) return mailFrames ?? (mailFrames = MakeSingleArmFrames());
        return rightSupportFrames ?? (rightSupportFrames = MakeSingleArmFrames(true));
    }

    private void SetEdgeFrame(BitmapSource[] frames, double position)
    {
        double sample = position * (frames.Length - 1);
        int first = (int)sample;
        edgeBody.Source = first == frames.Length - 1 ? frames[first] :
            blender.Blend(frames[first], frames[first + 1], sample - first);
    }

    private BitmapSource[] MakeCrouchFrames()
    {
        const int waist = 306;
        int width = standing.PixelWidth, height = standing.PixelHeight;
        var upper = new CroppedBitmap(standing, new Int32Rect(0, 0, width, waist));
        var lower = new CroppedBitmap(standing, new Int32Rect(0, waist, width, height - waist));
        var frames = new BitmapSource[7];
        frames[0] = standing;
        for (int i = 1; i < frames.Length; i++)
        {
            double fold = 1 - 0.40 * i / (frames.Length - 1);
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawImage(upper, new Rect(0, 0, width, waist));
                drawing.DrawImage(lower, new Rect(0, waist, width, (height - waist) * fold));
            }
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            frames[i] = bitmap;
        }
        return frames;
    }

    private double EdgeFaceHalfExtent(double angle)
    {
        double radians = angle * Math.PI / 180;
        double cosine = Math.Abs(Math.Cos(radians)), sine = Math.Abs(Math.Sin(radians));
        return edgeInward.X == 0
            ? (edgeFace.Width * sine + edgeFace.Height * cosine) / 2
            : (edgeFace.Width * cosine + edgeFace.Height * sine) / 2;
    }

    private void ForgetEdgeDock()
    {
        edgeDockAnchor = null;
        edgePreviewUsed = false;
        edgeWakePointerKnown = false;
        edgeReturnTimer.Stop();
        edgeReturnClock.Reset();
    }

    private void FinishEdgePreview(bool used)
    {
        ResetEdgeDrawing();
        edgePreviewUsed = used;
        edgeReturnClock.Reset();
        edgeReturnTimer.Start();
    }

    private void RevealEdgeForAction()
    {
        if (EdgeDockActive) FinishEdgePreview(true);
        else if (edgeDockAnchor.HasValue) edgePreviewUsed = true;
    }

    private void CheckEdgeReturn()
    {
        if (!edgeDockAnchor.HasValue || !IsVisible)
        {
            ForgetEdgeDock();
            return;
        }

        bool busy = pressed || dragging || singleClickTimer.IsEnabled || menu.IsOpen || mailPopup.IsOpen ||
            settingsOpen || quickPromptOpen || BoardVisible || MailPoseActive || IsMenuMotion(motion) ||
            syncWindow != null || requestedMail != 0 || taskOpening != null;
        if (busy)
        {
            edgePreviewUsed = true;
            edgeReturnClock.Reset();
            return;
        }

        if (!edgePreviewUsed && EdgePreviewContainsPointer())
        {
            edgeReturnClock.Reset();
            return;
        }

        if (!edgeReturnClock.IsRunning) edgeReturnClock.Start();
        if (edgeReturnClock.Elapsed.TotalSeconds < EdgeReturnSeconds) return;

        Point anchor = edgeDockAnchor.Value;
        var point = new NativePoint { X = (int)anchor.X, Y = (int)anchor.Y };
        var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        NativeRectangle window;
        if (source == null || source.CompositionTarget == null || !GetWindowRect(handle, out window) ||
            !GetMonitorInfo(MonitorFromPoint(point, 2), ref monitor))
        {
            ForgetEdgeDock();
            return;
        }
        int width = window.Right - window.Left, height = window.Bottom - window.Top;
        if (width > monitor.Work.Right - monitor.Work.Left || height > monitor.Work.Bottom - monitor.Work.Top)
        {
            ForgetEdgeDock();
            return;
        }

        Point target = EdgeWindowOrigin(dockedSide, monitor.Work, width, height, anchor);
        var from = new Point(window.Left, window.Top);
        double travel = (target - from).Length;
        if (travel <= 12)
        {
            if (!DockAtEdge(dockedSide, monitor.Work, window, handle, source.CompositionTarget.TransformFromDevice, anchor))
                ForgetEdgeDock();
            return;
        }

        // An operation such as resizing can move the window away from its perch.
        edgeTravelStart = from;
        edgeTravelEnd = target;
        edgeTravelWork = monitor.Work;
        edgeTravelSeconds = Math.Min(0.70, 0.22 + travel / 1800);
        edgeReturnTimer.Stop();
        ClearHover();
        StandStill();
        edgePhase = EdgeDockPhase.Returning;
        petButton.IsHitTestVisible = false;
        edgeClock.Restart();
        edgeTimer.Start();
    }

    private void MoveBackToEdge()
    {
        var handle = new WindowInteropHelper(this).Handle;
        double progress = Math.Min(1, edgeClock.Elapsed.TotalSeconds / edgeTravelSeconds);
        Point position = edgeTravelStart + (edgeTravelEnd - edgeTravelStart) * Ease(progress);
        if (!SetWindowPos(handle, IntPtr.Zero, (int)position.X, (int)position.Y, 0, 0, KeepSizeOrderAndActivation))
        {
            ExitEdgeDock();
            return;
        }
        if (progress < 1) return;
        var source = HwndSource.FromHwnd(handle);
        NativeRectangle window;
        if (source == null || source.CompositionTarget == null || !GetWindowRect(handle, out window) ||
            !DockAtEdge(dockedSide, edgeTravelWork, window, handle, source.CompositionTarget.TransformFromDevice, edgeTravelEnd))
            ExitEdgeDock();
    }

    private bool EdgePreviewContainsPointer()
    {
        NativePoint pointer;
        if (!GetCursorPos(out pointer)) return true;
        Point position = stage.PointFromScreen(new Point(pointer.X, pointer.Y));
        var area = normalEdgeArt;
        area.Inflate(9, 9);
        if (area.Contains(position)) return true;
        // The character moves away from the initial hover point. A stationary pointer has not left.
        if (!edgeWakePointerKnown) return false;
        Point entry = stage.PointFromScreen(new Point(edgeWakePointer.X, edgeWakePointer.Y));
        return (entry - position).Length <= 9;
    }

    private void ExitEdgeDock()
    {
        if (!EdgeDockActive && !edgeDockAnchor.HasValue) return;
        ForgetEdgeDock();
        if (EdgeDockActive) ResetEdgeDrawing();
    }

    private void ResetEdgeDrawing()
    {
        edgeTimer.Stop();
        edgePhase = EdgeDockPhase.None;
        edgeLayer.Visibility = Visibility.Collapsed;
        edgeLayer.IsHitTestVisible = false;
        stage.ClipToBounds = false;
        petButton.IsHitTestVisible = true;
        spriteViewport.Opacity = shadow.Opacity = petOpacity;
        StandStill();
        StartMailTimer();
    }

    private void OnDockDisplayChanged(object sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted) return;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!EdgeDockActive && !edgeDockAnchor.HasValue) return;
            ExitEdgeDock();
            var hwnd = new WindowInteropHelper(this).Handle;
            NativeRectangle rectangle;
            if (!GetWindowRect(hwnd, out rectangle)) return;
            var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
            if (!GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref monitor)) return;
            int left = Math.Max(monitor.Work.Left, Math.Min(monitor.Work.Right - (rectangle.Right - rectangle.Left), rectangle.Left));
            int top = Math.Max(monitor.Work.Top, Math.Min(monitor.Work.Bottom - (rectangle.Bottom - rectangle.Top), rectangle.Top));
            SetWindowPos(hwnd, IntPtr.Zero, left, top, 0, 0, KeepSizeOrderAndActivation);
        }));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
}
