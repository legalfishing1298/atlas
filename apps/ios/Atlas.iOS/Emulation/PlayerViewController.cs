using AudioToolbox;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using UIKit;

namespace Atlas.iOS.Emulation;

/// <summary>
/// Plays one game with a built-in core (mGBA or melonDS), full screen, with see-through touch controls over the picture.
/// While it runs, the in-game save is copied every few seconds to <c>checkpoint</c> (a private session file, never the
/// collection) so a crash or a killed app does not lose progress. When the player taps Done, <see cref="Finished"/>
/// receives the final save memory.
/// </summary>
public sealed class PlayerViewController(IGameCore core, string gamePath, byte[]? save, string title, string scratch, string checkpoint) : UIViewController
{
    public TaskCompletionSource<byte[]?> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<UIView> screens = [];
    private TouchPad dpad = null!, face = null!, shoulderL = null!, shoulderR = null!, menu = null!;
    private readonly UIButton done = UIButton.FromType(UIButtonType.System);
    /// <summary>Sideways layouts for two screens: side by side, large top screen, large touch screen. Kept between games.</summary>
    private readonly UIButton layoutButton = UIButton.FromType(UIButtonType.System);
    private const string LayoutKey = "atlas.player.sidewaysLayout";
    private int sideways = (int)NSUserDefaults.StandardUserDefaults.IntForKey(LayoutKey);
    private CADisplayLink? loop;
    private OutputAudioQueue? audio;
    private byte[]? lastCheckpoint;
    private int frames;
#if DEBUG
    private DateTime speedFrom;
#endif
    private NSObject[] observers = [];

    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations() => UIInterfaceOrientationMask.All;
    public override bool PrefersStatusBarHidden() => true;
    public override bool PrefersHomeIndicatorAutoHidden => true;

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View!.BackgroundColor = UIColor.Black;
        View.MultipleTouchEnabled = true;
        for (var i = 0; i < (core.HasTouch ? 2 : 1); i++)
        {
            UIView screen = core.HasTouch && i == 1 ? new TouchScreen(core) : new UIView();
            screen.BackgroundColor = UIColor.Black;
            screen.Layer.MagnificationFilter = CALayer.FilterNearest; // crisp pixels
            screen.Layer.ContentsGravity = CALayer.GravityResizeAspect;
            screens.Add(screen);
            View.AddSubview(screen);
        }
        dpad = TouchPad.DPad(core);
        face = core.HasXY ? TouchPad.Diamond(core) : TouchPad.Face(core);
        shoulderL = TouchPad.Single(core, "L", GameButton.L);
        shoulderR = TouchPad.Single(core, "R", GameButton.R);
        menu = TouchPad.Menu(core);
        done.SetTitle("Done", UIControlState.Normal);
        done.SetTitleColor(UIColor.FromWhiteAlpha(1, 0.85f), UIControlState.Normal);
        done.BackgroundColor = UIColor.FromWhiteAlpha(0, 0.3f);
        done.Layer.BorderWidth = 1;
        done.Layer.BorderColor = UIColor.FromWhiteAlpha(1, 0.35f).CGColor;
        done.Layer.CornerRadius = 16;
        done.AccessibilityLabel = $"Stop playing {title}";
        done.TouchUpInside += (_, _) => Stop();
        layoutButton.SetTitle("Screens", UIControlState.Normal);
        layoutButton.SetTitleColor(UIColor.FromWhiteAlpha(1, 0.85f), UIControlState.Normal);
        layoutButton.BackgroundColor = UIColor.FromWhiteAlpha(0, 0.3f);
        layoutButton.Layer.BorderWidth = 1;
        layoutButton.Layer.BorderColor = UIColor.FromWhiteAlpha(1, 0.35f).CGColor;
        layoutButton.Layer.CornerRadius = 16;
        layoutButton.AccessibilityLabel = "Change the screen layout";
        layoutButton.TouchUpInside += (_, _) =>
        {
            sideways = (sideways + 1) % 3;
            NSUserDefaults.StandardUserDefaults.SetInt(sideways, LayoutKey);
            View!.SetNeedsLayout();
        };
        foreach (var v in new UIView[] { dpad, face, shoulderL, shoulderR, menu, done, layoutButton }) View.AddSubview(v);

        core.Load(gamePath, save, scratch);
        lastCheckpoint = core.SaveMemory();
        StartAudio();
        loop = CADisplayLink.Create(Tick);
        loop.PreferredFrameRateRange = new CAFrameRateRange { Minimum = 60, Maximum = 60, Preferred = 60 };
        loop.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
        observers =
        [
            NSNotificationCenter.DefaultCenter.AddObserver(UIApplication.WillResignActiveNotification, _ => { if (loop is not null) loop.Paused = true; Checkpoint(); audio?.Pause(); }),
            NSNotificationCenter.DefaultCenter.AddObserver(UIApplication.DidBecomeActiveNotification, _ => { if (loop is not null) loop.Paused = false; audio?.Start(); }),
        ];
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        var b = View!.Bounds;
        var safe = View.SafeAreaInsets;
        var room = new CGRect(b.X + safe.Left, b.Y + safe.Top, b.Width - safe.Left - safe.Right, b.Height - safe.Top - safe.Bottom);
        var landscape = b.Width > b.Height;
        var shown = core.Screens;
        nfloat aspect = shown.Count > 0 ? (nfloat)shown[0].Width / shown[0].Height : (core.HasTouch ? 4f / 3 : 1.5f);
        nfloat pictureBottom;
        if (screens.Count == 1)
        {
            // As large as the screen allows, kept in proportion; the controls float over it.
            var w = room.Width; var h = w / aspect;
            if (h > room.Height) { h = room.Height; w = h * aspect; }
            screens[0].Frame = new CGRect(room.X + (room.Width - w) / 2, landscape ? room.Y + (room.Height - h) / 2 : room.Y + 8, w, h);
            pictureBottom = screens[0].Frame.Bottom;
        }
        else if (landscape && sideways != 0)
        {
            // One screen as tall as the display allows (at most three quarters of the width), the other in the space beside
            // it, below the shoulder button so the pads overlap it least.
            var bigIndex = sideways == 1 ? 0 : 1;
            nfloat Ratio(int i) => shown.Count > i && shown[i].Height > 0 ? (nfloat)shown[i].Width / shown[i].Height : aspect;
            nfloat bigH = room.Height, bigW = bigH * Ratio(bigIndex);
            if (bigW > room.Width * 0.75f) { bigW = room.Width * 0.75f; bigH = bigW / Ratio(bigIndex); }
            nfloat smallW = room.Width - bigW - 8, smallH = smallW / Ratio(1 - bigIndex);
            if (smallH > room.Height - 54) { smallH = room.Height - 54; smallW = smallH * Ratio(1 - bigIndex); }
            var bigX = bigIndex == 0 ? room.X : room.Right - bigW;
            var smallX = bigIndex == 0 ? room.Right - smallW : room.X;
            screens[bigIndex].Frame = new CGRect(bigX, room.Y + (room.Height - bigH) / 2, bigW, bigH);
            screens[1 - bigIndex].Frame = new CGRect(smallX, room.Y + 50, smallW, smallH);
            pictureBottom = room.Bottom;
        }
        else if (landscape)
        {
            // DS sideways: the two screens side by side, as large as fits.
            var w = (nfloat)Math.Min(room.Width / 2, room.Height * aspect); var h = w / aspect;
            var x = room.X + (room.Width - 2 * w) / 2; var y = room.Y + (room.Height - h) / 2;
            screens[0].Frame = new CGRect(x, y, w, h);
            screens[1].Frame = new CGRect(x + w, y, w, h);
            pictureBottom = y + h;
        }
        else
        {
            // DS upright: top screen above the touch screen, leaving room for the controls below.
            var h = (nfloat)Math.Min(room.Width / aspect, (room.Height - Controls) / 2); var w = h * aspect;
            var x = room.X + (room.Width - w) / 2;
            screens[0].Frame = new CGRect(x, room.Y + 4, w, h);
            screens[1].Frame = new CGRect(x, room.Y + 4 + h, w, h);
            pictureBottom = room.Y + 4 + 2 * h;
        }
        if (landscape)
        {
            // Sideways: pads in the lower corners, shoulders in the upper corners, over the picture.
            var pad = (nfloat)Math.Min(150, room.Height * 0.4);
            dpad.Frame = new CGRect(room.X + 12, room.Bottom - pad - 22, pad, pad);
            face.Frame = new CGRect(room.Right - pad - 12, room.Bottom - pad - 22, pad, pad);
            shoulderL.Frame = new CGRect(room.X + 12, room.Y + 8, 100, 38);
            shoulderR.Frame = new CGRect(room.Right - 112, room.Y + 8, 100, 38);
            menu.Frame = new CGRect(room.GetMidX() - 90, room.Bottom - 40, 180, 34);
            done.Frame = new CGRect(room.GetMidX() - 36, room.Y + 4, 72, 32);
            layoutButton.Frame = new CGRect(room.GetMidX() + 44, room.Y + 4, 92, 32);
        }
        else
        {
            // Upright: below the picture, a row of L / Done / R, then the pads, then Select / Start, kept near the thumbs.
            var menuTop = room.Bottom - 40;
            var pad = (nfloat)Math.Min(165, Math.Min(room.Width * 0.42, menuTop - 8 - (pictureBottom + 56)));
            var padTop = (nfloat)Math.Max(pictureBottom + 56, menuTop - 8 - pad);
            var rowTop = padTop - 48;
            dpad.Frame = new CGRect(room.X + 12, padTop, pad, pad);
            face.Frame = new CGRect(room.Right - pad - 12, padTop, pad, pad);
            shoulderL.Frame = new CGRect(room.X + 12, rowTop, 100, 38);
            shoulderR.Frame = new CGRect(room.Right - 112, rowTop, 100, 38);
            done.Frame = new CGRect(room.GetMidX() - 36, rowTop + 3, 72, 32);
            menu.Frame = new CGRect(room.GetMidX() - 90, menuTop, 180, 34);
        }
    }

    public override void ViewWillLayoutSubviews()
    {
        base.ViewWillLayoutSubviews();
        // Only two screens held sideways have a choice of layout; upright they already use the full width.
        layoutButton.Hidden = screens.Count < 2 || View!.Bounds.Width <= View.Bounds.Height;
    }

    /// <summary>Height kept free below the DS screens when upright: shoulder row, pads and Select / Start.</summary>
    private const int Controls = 250;

    private void Tick()
    {
        core.RunFrame();
        var shown = core.Screens;
        for (var i = 0; i < Math.Min(shown.Count, screens.Count); i++) screens[i].Layer.Contents = Image(shown[i]);
        if (++frames % 300 == 0)
        {
            Checkpoint(); // about every five seconds
#if DEBUG
            var now = DateTime.UtcNow;
            if (speedFrom != default) Console.WriteLine($"[Atlas player] {300 / (now - speedFrom).TotalSeconds:F1} frames/s (game runs at 60)");
            speedFrom = now;
#endif
        }
        if (frames == 1) View!.SetNeedsLayout(); // the core reports its picture size on the first frame
    }

    private static CGImage Image(GameScreen screen)
    {
        using var provider = new CGDataProvider(screen.Rgba, 0, screen.Rgba.Length);
        using var space = CGColorSpace.CreateDeviceRGB();
        return new CGImage(screen.Width, screen.Height, 8, 32, screen.Width * 4, space,
            CGBitmapFlags.NoneSkipLast | CGBitmapFlags.ByteOrderDefault, provider, null, false, CGColorRenderingIntent.Default);
    }

    /// <summary>Copies the in-game save to the private session file when it changed (written beside, then moved).</summary>
    private void Checkpoint()
    {
        var current = core.SaveMemory();
        if (current is null || (lastCheckpoint is not null && current.AsSpan().SequenceEqual(lastCheckpoint))) return;
        var staged = checkpoint + ".tmp";
        File.WriteAllBytes(staged, current);
        File.Move(staged, checkpoint, true);
        lastCheckpoint = current;
    }

    private unsafe void StartAudio()
    {
        audio = new OutputAudioQueue(AudioStreamBasicDescription.CreateLinearPCM(core.SampleRate, 2, 16));
        const int bytes = 2048 * 4; // 2048 stereo frames
        audio.BufferCompleted += (_, e) => Fill(e.IntPtrBuffer, bytes);
        for (var i = 0; i < 3; i++)
        {
            audio.AllocateBuffer(bytes, out AudioQueueBuffer* buffer);
            Fill((IntPtr)buffer, bytes);
        }
        audio.Start();
    }

    private unsafe void Fill(IntPtr pointer, int bytes)
    {
        var buffer = (AudioQueueBuffer*)pointer;
        core.Audio.Read(new Span<short>((void*)buffer->AudioData, bytes / 2));
        buffer->AudioDataByteSize = (uint)bytes;
        audio?.EnqueueBuffer(pointer, bytes, null);
    }

    private void Stop()
    {
        if (loop is null) return;
        loop.Invalidate(); loop = null;
        foreach (var o in observers) NSNotificationCenter.DefaultCenter.RemoveObserver(o);
        Checkpoint();
        var final = core.SaveMemory();
        audio?.Stop(true); audio?.Dispose(); audio = null;
        core.Unload();
        DismissViewController(true, () => Finished.TrySetResult(final));
    }
}

/// <summary>The DS or 3DS touch screen: a finger on it is the stylus, in the screen's own pixels.</summary>
public sealed class TouchScreen(IGameCore core) : UIView
{
    private UITouch? stylus;
    private void Send(UITouch touch, bool down)
    {
        var p = touch.LocationInView(this);
        var s = core.Screens.Count > 1 ? core.Screens[1] : null;
        nfloat w = s?.Width ?? 256, h = s?.Height ?? 192;
        // The picture is fitted inside the view in proportion, so measure from the picture, not the whole view.
        var scale = (nfloat)Math.Min(Bounds.Width / w, Bounds.Height / h);
        nfloat left = (Bounds.Width - w * scale) / 2, top = (Bounds.Height - h * scale) / 2;
        core.SetTouch(down, (int)((p.X - left) / scale), (int)((p.Y - top) / scale));
    }
    public override void TouchesBegan(NSSet touches, UIEvent? evt) { if (stylus is null && touches.AnyObject is UITouch t) { stylus = t; Send(t, true); } }
    public override void TouchesMoved(NSSet touches, UIEvent? evt) { if (stylus is not null && touches.Contains(stylus)) Send(stylus, true); }
    public override void TouchesEnded(NSSet touches, UIEvent? evt) { if (stylus is not null && touches.Contains(stylus)) { Send(stylus, false); stylus = null; } }
    public override void TouchesCancelled(NSSet touches, UIEvent? evt) => TouchesEnded(touches, evt);
}

/// <summary>A touch area that holds buttons while fingers are on them; several pads can be held at once.</summary>
public sealed class TouchPad : UIView
{
    private readonly IGameCore core;
    private readonly Func<CGPoint, CGSize, GameButton[]> hit;
    private readonly Dictionary<UITouch, GameButton[]> held = new();
    private TouchPad(IGameCore core, Func<CGPoint, CGSize, GameButton[]> hit) { this.core = core; this.hit = hit; MultipleTouchEnabled = true; }

    private static UILabel Label(string text, nfloat size) => new()
    {
        Text = text, TextColor = UIColor.FromWhiteAlpha(1, 0.8f), TextAlignment = UITextAlignment.Center,
        Font = UIFont.BoldSystemFontOfSize(size), BackgroundColor = UIColor.FromWhiteAlpha(0, 0.22f), ClipsToBounds = true,
        // See-through: the game shows beneath. A faint dark fill and light outline keep it readable on bright and dark scenes.
        Layer = { BorderWidth = 1, BorderColor = UIColor.FromWhiteAlpha(1, 0.35f).CGColor },
    };

    /// <summary>The angle of a touch from the pad's centre, in degrees (0 = right, 90 = down), or null in the dead zone.</summary>
    private static double? Angle(CGPoint p, CGSize s)
    {
        nfloat dx = p.X - s.Width / 2, dy = p.Y - s.Height / 2;
        return Math.Sqrt(dx * dx + dy * dy) < s.Width * 0.12 ? null : Math.Atan2(dy, dx) * 180 / Math.PI;
    }

    /// <summary>Eight directions: the touch's angle from the centre picks one or two arrows.</summary>
    public static TouchPad DPad(IGameCore core)
    {
        var pad = new TouchPad(core, (p, s) =>
        {
            if (Angle(p, s) is not { } angle) return [];
            var list = new List<GameButton>();
            if (angle is > -67.5 and < 67.5) list.Add(GameButton.Right);
            if (angle is > 22.5 and < 157.5) list.Add(GameButton.Down);
            if (angle is > 112.5 or < -112.5) list.Add(GameButton.Left);
            if (angle is < -22.5 and > -157.5) list.Add(GameButton.Up);
            return list.ToArray();
        });
        foreach (var (text, x, y) in new[] { ("▲", 1, 0), ("▼", 1, 2), ("◀", 0, 1), ("▶", 2, 1) })
            pad.AddSubview(new Cell(Label(text, 22), x, y, round: false));
        pad.AccessibilityLabel = "Direction pad";
        return pad;
    }

    /// <summary>Game Boy Advance: A on the upper right, B on the lower left.</summary>
    public static TouchPad Face(IGameCore core)
    {
        var pad = new TouchPad(core, (p, s) => p.X + (s.Height - p.Y) > s.Width ? [GameButton.A] : [GameButton.B]);
        pad.AddSubview(new Round(Label("A", 26), 0.55f, 0.08f));
        pad.AddSubview(new Round(Label("B", 26), 0.05f, 0.5f));
        return pad;
    }

    /// <summary>DS: X top, A right, B bottom, Y left, picked by the touch's direction from the centre.</summary>
    public static TouchPad Diamond(IGameCore core)
    {
        var pad = new TouchPad(core, (p, s) => Angle(p, s) switch
        {
            null => [],
            > -45 and <= 45 => [GameButton.A],
            > 45 and <= 135 => [GameButton.B],
            > -135 and <= -45 => [GameButton.X],
            _ => [GameButton.Y],
        });
        foreach (var (text, x, y) in new[] { ("X", 1, 0), ("B", 1, 2), ("Y", 0, 1), ("A", 2, 1) })
            pad.AddSubview(new Cell(Label(text, 20), x, y, round: true));
        return pad;
    }

    public static TouchPad Single(IGameCore core, string text, GameButton button)
    {
        var pad = new TouchPad(core, (_, _) => [button]);
        var label = Label(text, 18); label.Layer.CornerRadius = 12;
        pad.AddSubview(new Fill(label));
        return pad;
    }

    public static TouchPad Menu(IGameCore core)
    {
        var pad = new TouchPad(core, (p, s) => p.X < s.Width / 2 ? [GameButton.Select] : [GameButton.Start]);
        var select = Label("SELECT", 12); var start = Label("START", 12);
        select.Layer.CornerRadius = start.Layer.CornerRadius = 14;
        pad.AddSubview(new Half(select, 0)); pad.AddSubview(new Half(start, 1));
        return pad;
    }

    public override void LayoutSubviews() { base.LayoutSubviews(); foreach (var v in Subviews) (v as Placed)?.Place(Bounds.Size); }

    private void Update(NSSet touches, bool lifted)
    {
        foreach (UITouch touch in touches)
        {
            if (held.Remove(touch, out var before)) foreach (var b in before) core.SetButton(b, false);
            if (lifted) continue;
            held[touch] = hit(touch.LocationInView(this), Bounds.Size);
        }
        foreach (var buttons in held.Values) foreach (var b in buttons) core.SetButton(b, true);
    }

    public override void TouchesBegan(NSSet touches, UIEvent? evt) => Update(touches, false);
    public override void TouchesMoved(NSSet touches, UIEvent? evt) => Update(touches, false);
    public override void TouchesEnded(NSSet touches, UIEvent? evt) => Update(touches, true);
    public override void TouchesCancelled(NSSet touches, UIEvent? evt) => Update(touches, true);

    private abstract class Placed(UILabel label) : UIView
    {
        protected UILabel Label { get; } = label;
        public abstract void Place(CGSize size);
        protected void Init() { UserInteractionEnabled = false; AddSubview(Label); }
    }
    /// <summary>One cell of a 3×3 grid (arrows, or the DS face buttons).</summary>
    private sealed class Cell : Placed
    {
        private readonly int x, y; private readonly bool round;
        public Cell(UILabel l, int x, int y, bool round) : base(l) { this.x = x; this.y = y; this.round = round; Init(); }
        public override void Place(CGSize s)
        {
            var c = s.Width / 3; Frame = new CGRect(x * c, y * c, c, c);
            Label.Frame = Bounds.Inset(3, 3); Label.Layer.CornerRadius = round ? (c - 6) / 2 : 10;
        }
    }
    private sealed class Round : Placed
    {
        private readonly nfloat fx, fy;
        public Round(UILabel l, nfloat fx, nfloat fy) : base(l) { this.fx = fx; this.fy = fy; Init(); }
        public override void Place(CGSize s) { var d = s.Width * 0.42f; Frame = new CGRect(s.Width * fx, s.Height * fy, d, d); Label.Frame = Bounds; Label.Layer.CornerRadius = d / 2; }
    }
    private sealed class Fill : Placed
    {
        public Fill(UILabel l) : base(l) { Init(); }
        public override void Place(CGSize s) { Frame = new CGRect(CGPoint.Empty, s); Label.Frame = Bounds; }
    }
    private sealed class Half : Placed
    {
        private readonly int side;
        public Half(UILabel l, int side) : base(l) { this.side = side; Init(); }
        public override void Place(CGSize s) { Frame = new CGRect(side * s.Width / 2, 0, s.Width / 2, s.Height); Label.Frame = Bounds.Inset(6, 0); }
    }
}
