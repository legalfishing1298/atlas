using AudioToolbox;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using UIKit;

namespace Atlas.iOS.Emulation;

/// <summary>
/// Plays one Game Boy / Game Boy Advance game with mGBA, full screen, with touch controls. While it runs, the in-game
/// save is copied every few seconds to <c>checkpoint</c> (a private session file, never the collection) so a crash or a
/// killed app does not lose progress. When the player taps Done, <see cref="Finished"/> receives the final save memory.
/// </summary>
public sealed class PlayerViewController(byte[] game, string title, string scratch, string checkpoint) : UIViewController
{
    public TaskCompletionSource<byte[]?> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly UIView screen = new() { BackgroundColor = UIColor.Black };
    private readonly TouchPad dpad = TouchPad.DPad();
    private readonly TouchPad face = TouchPad.Face();
    private readonly TouchPad shoulderL = TouchPad.Single("L", MgbaCore.Button.L);
    private readonly TouchPad shoulderR = TouchPad.Single("R", MgbaCore.Button.R);
    private readonly TouchPad menu = TouchPad.Menu();
    private readonly UIButton done = UIButton.FromType(UIButtonType.System);
    private CADisplayLink? loop;
    private OutputAudioQueue? audio;
    private byte[]? lastCheckpoint;
    private int frames;
    private NSObject[] observers = [];

    public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations() => UIInterfaceOrientationMask.All;
    public override bool PrefersStatusBarHidden() => true;
    public override bool PrefersHomeIndicatorAutoHidden => true;

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();
        View!.BackgroundColor = UIColor.Black;
        View.MultipleTouchEnabled = true;
        screen.Layer.MagnificationFilter = CALayer.FilterNearest; // crisp pixels
        screen.Layer.ContentsGravity = CALayer.GravityResizeAspect;
        done.SetTitle("Done", UIControlState.Normal);
        done.SetTitleColor(UIColor.FromWhiteAlpha(1, 0.7f), UIControlState.Normal);
        done.BackgroundColor = UIColor.FromWhiteAlpha(1, 0.1f);
        done.Layer.CornerRadius = 16;
        done.AccessibilityLabel = $"Stop playing {title}";
        done.TouchUpInside += (_, _) => Stop();
        foreach (var v in new UIView[] { screen, dpad, face, shoulderL, shoulderR, menu, done }) View.AddSubview(v);

        MgbaCore.Load(game, "game.gba", scratch);
        lastCheckpoint = MgbaCore.SaveMemory();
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
        nfloat aspect = MgbaCore.Height > 0 ? (nfloat)MgbaCore.Width / MgbaCore.Height : 1.5f;
        // The picture is as large as the screen allows (kept in proportion); the controls float over it, see-through.
        var room = new CGRect(b.X + safe.Left, b.Y + safe.Top, b.Width - safe.Left - safe.Right, b.Height - safe.Top - safe.Bottom);
        var w = room.Width; var h = w / aspect;
        if (h > room.Height) { h = room.Height; w = h * aspect; }
        var landscape = b.Width > b.Height;
        screen.Frame = new CGRect(room.X + (room.Width - w) / 2, landscape ? room.Y + (room.Height - h) / 2 : room.Y + 8, w, h);
        var pad = (nfloat)Math.Min(landscape ? 160 : 170, Math.Min(room.Width, room.Height) * (landscape ? 0.4 : 0.44));
        var bottom = room.Bottom - 12;
        dpad.Frame = new CGRect(room.X + 12, bottom - pad - (landscape ? 10 : 56), pad, pad);
        face.Frame = new CGRect(room.Right - pad - 12, bottom - pad - (landscape ? 10 : 56), pad, pad);
        var shoulderTop = landscape ? room.Y + 8 : dpad.Frame.Y - 60;
        shoulderL.Frame = new CGRect(room.X + 12, shoulderTop, 110, 40);
        shoulderR.Frame = new CGRect(room.Right - 122, shoulderTop, 110, 40);
        menu.Frame = new CGRect(room.GetMidX() - 90, bottom - 34, 180, 34);
        done.Frame = new CGRect(room.GetMidX() - 36, room.Y + (landscape ? 4 : h + 16), 72, 32);
    }

    private void Tick()
    {
        MgbaCore.RunFrame();
        if (MgbaCore.Frame.Length > 0) screen.Layer.Contents = Image();
        if (++frames % 300 == 0) Checkpoint(); // about every five seconds
        if (frames == 1) View!.SetNeedsLayout(); // the core reports its picture size on the first frame
    }

    private CGImage Image()
    {
        using var provider = new CGDataProvider(MgbaCore.Frame, 0, MgbaCore.Frame.Length);
        using var space = CGColorSpace.CreateDeviceRGB();
        return new CGImage(MgbaCore.Width, MgbaCore.Height, 8, 32, MgbaCore.Width * 4, space,
            CGBitmapFlags.NoneSkipLast | CGBitmapFlags.ByteOrderDefault, provider, null, false, CGColorRenderingIntent.Default);
    }

    /// <summary>Copies the in-game save to the private session file when it changed (written beside, then moved).</summary>
    private void Checkpoint()
    {
        var save = MgbaCore.SaveMemory();
        if (save is null || (lastCheckpoint is not null && save.AsSpan().SequenceEqual(lastCheckpoint))) return;
        var staged = checkpoint + ".tmp";
        File.WriteAllBytes(staged, save);
        File.Move(staged, checkpoint, true);
        lastCheckpoint = save;
    }

    private unsafe void StartAudio()
    {
        audio = new OutputAudioQueue(AudioStreamBasicDescription.CreateLinearPCM(MgbaCore.SampleRate, 2, 16));
        const int bytes = 2048 * 4; // 2048 stereo frames, about 60 ms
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
        MgbaCore.Audio.Read(new Span<short>((void*)buffer->AudioData, bytes / 2));
        buffer->AudioDataByteSize = (uint)bytes;
        audio?.EnqueueBuffer(pointer, bytes, null);
    }

    private void Stop()
    {
        if (loop is null) return;
        loop.Invalidate(); loop = null;
        foreach (var o in observers) NSNotificationCenter.DefaultCenter.RemoveObserver(o);
        Checkpoint();
        var save = MgbaCore.SaveMemory();
        audio?.Stop(true); audio?.Dispose(); audio = null;
        MgbaCore.Unload();
        DismissViewController(true, () => Finished.TrySetResult(save));
    }
}

/// <summary>A touch area that holds buttons while fingers are on them; several pads can be held at once.</summary>
public sealed class TouchPad : UIView
{
    private readonly Func<CGPoint, CGSize, MgbaCore.Button[]> hit;
    private readonly Dictionary<UITouch, MgbaCore.Button[]> held = new();
    private TouchPad(Func<CGPoint, CGSize, MgbaCore.Button[]> hit) { this.hit = hit; MultipleTouchEnabled = true; }

    private static UILabel Label(string text, nfloat size) => new()
    {
        Text = text, TextColor = UIColor.FromWhiteAlpha(1, 0.6f), TextAlignment = UITextAlignment.Center,
        Font = UIFont.BoldSystemFontOfSize(size), BackgroundColor = UIColor.FromWhiteAlpha(1, 0.1f), ClipsToBounds = true,
        // See-through: the game shows beneath; a faint outline keeps the button findable on bright scenes.
        Layer = { BorderWidth = 1, BorderColor = UIColor.FromWhiteAlpha(1, 0.25f).CGColor },
    };

    /// <summary>Eight directions: the touch's angle from the centre picks one or two arrows.</summary>
    public static TouchPad DPad()
    {
        var pad = new TouchPad((p, s) =>
        {
            nfloat dx = p.X - s.Width / 2, dy = p.Y - s.Height / 2;
            if (Math.Sqrt(dx * dx + dy * dy) < s.Width * 0.12) return [];
            var angle = Math.Atan2(dy, dx) * 180 / Math.PI; // 0 = right, 90 = down
            var list = new List<MgbaCore.Button>();
            if (angle is > -67.5 and < 67.5) list.Add(MgbaCore.Button.Right);
            if (angle is > 22.5 and < 157.5) list.Add(MgbaCore.Button.Down);
            if (angle is > 112.5 or < -112.5) list.Add(MgbaCore.Button.Left);
            if (angle is < -22.5 and > -157.5) list.Add(MgbaCore.Button.Up);
            return list.ToArray();
        });
        foreach (var (text, x, y) in new[] { ("▲", 1, 0), ("▼", 1, 2), ("◀", 0, 1), ("▶", 2, 1) })
            pad.AddSubview(new Arrow(Label(text, 22), x, y));
        pad.AccessibilityLabel = "Direction pad";
        return pad;
    }

    /// <summary>A on the upper right, B on the lower left, as on the handheld.</summary>
    public static TouchPad Face()
    {
        var pad = new TouchPad((p, s) => p.X + (s.Height - p.Y) > s.Width ? [MgbaCore.Button.A] : [MgbaCore.Button.B]);
        pad.AddSubview(new Round(Label("A", 26), 0.55f, 0.08f));
        pad.AddSubview(new Round(Label("B", 26), 0.05f, 0.5f));
        return pad;
    }

    public static TouchPad Single(string text, MgbaCore.Button button)
    {
        var pad = new TouchPad((_, _) => [button]);
        var label = Label(text, 18); label.Layer.CornerRadius = 12;
        pad.AddSubview(new Fill(label));
        return pad;
    }

    public static TouchPad Menu()
    {
        var pad = new TouchPad((p, s) => p.X < s.Width / 2 ? [MgbaCore.Button.Select] : [MgbaCore.Button.Start]);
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
            if (held.Remove(touch, out var before)) foreach (var b in before) MgbaCore.SetButton(b, false);
            if (lifted) continue;
            var now = hit(touch.LocationInView(this), Bounds.Size);
            held[touch] = now;
        }
        foreach (var buttons in held.Values) foreach (var b in buttons) MgbaCore.SetButton(b, true);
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
    private sealed class Arrow : Placed
    {
        private readonly int x, y;
        public Arrow(UILabel l, int x, int y) : base(l) { this.x = x; this.y = y; Init(); }
        public override void Place(CGSize s) { var c = s.Width / 3; Frame = new CGRect(x * c, y * c, c, c); Label.Frame = Bounds.Inset(3, 3); Label.Layer.CornerRadius = 10; }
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
