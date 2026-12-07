using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace NeonPulse
{
    public class GameMainForm : Form
    {
        private GameEngine engine;
        private Timer gameTimer;
        private Stopwatch clock;
        private double lastTickSec;
        private float scale = 1.0f;
        private string toastText = "";
        private float toastTimer = 0f;

        // Interactive HUD / menu hit boxes updated during Paint
        private List<KeyValuePair<RectangleF, Action>> clickZones = new List<KeyValuePair<RectangleF, Action>>();
        private bool hoveredInteractive = false;

        public GameEngine Engine { get { return engine; } }

        private int S(int px) { return (int)Math.Round(px * scale); }

        public GameMainForm(string statsPathOverride)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();

            IntPtr unused = Handle;
            scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));

            SynthAudio.Initialize();
            engine = new GameEngine(statsPathOverride);

            Text = "NeonPulse by GrafiGrow - Synthwave Reflex Arcade";
            Size = new Size(S(980), S(700));
            MinimumSize = new Size(S(820), S(580));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(10, 12, 24);
            Icon = LoadAppIcon();
            KeyPreview = true;

            try { NativeMethods.timeBeginPeriod(1); } catch { }

            clock = Stopwatch.StartNew();
            lastTickSec = clock.Elapsed.TotalSeconds;

            gameTimer = new Timer();
            gameTimer.Interval = 15; // ~64 Hz smooth tick
            gameTimer.Tick += OnGameTick;
            gameTimer.Start();

            KeyDown += OnKeyDownHandler;
            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            FormClosed += (s, e) =>
            {
                if (gameTimer != null) gameTimer.Stop();
                try { NativeMethods.timeEndPeriod(1); } catch { }
            };
        }

        private Icon LoadAppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); }
            catch { return SystemIcons.Application; }
        }

        private void OnGameTick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)(now - lastTickSec);
            lastTickSec = now;
            if (toastTimer > 0f) toastTimer = Math.Max(0f, toastTimer - dt);
            engine.Step(dt);
            Invalidate();
        }

        public void FreezeForShowcase(int stage)
        {
            if (gameTimer != null) gameTimer.Stop();
            engine.LoadShowcaseSnapshot(stage);
            Invalidate();
        }

        private void OnKeyDownHandler(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.M)
            {
                engine.ToggleMute();
                ShowToast(SynthAudio.Muted ? "Audio Muted (Press M to unmute)" : "Synth Audio Enabled");
                Invalidate();
                return;
            }

            if (engine.Phase == GamePhase.Title)
            {
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                {
                    engine.StartRun(engine.Mode);
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) engine.Mode = GameMode.Endless;
                else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) engine.Mode = GameMode.DailySeed;
                else if (e.KeyCode == Keys.D3 || e.KeyCode == Keys.NumPad3) engine.Mode = GameMode.Blitz60;
                Invalidate();
                return;
            }

            if (engine.Phase == GamePhase.Playing)
            {
                if (e.KeyCode == Keys.A || e.KeyCode == Keys.Left) { engine.MoveLane(-1); e.Handled = true; }
                else if (e.KeyCode == Keys.D || e.KeyCode == Keys.Right) { engine.MoveLane(1); e.Handled = true; }
                else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.W || e.KeyCode == Keys.Up) { engine.TriggerDash(); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.P) { engine.Phase = GamePhase.Paused; e.Handled = true; }
                else if (e.KeyCode == Keys.R) { engine.StartRun(engine.Mode); e.Handled = true; }
                Invalidate();
                return;
            }

            if (engine.Phase == GamePhase.Paused)
            {
                if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.P || e.KeyCode == Keys.Space) engine.Phase = GamePhase.Playing;
                else if (e.KeyCode == Keys.R) engine.StartRun(engine.Mode);
                else if (e.KeyCode == Keys.Q) engine.Phase = GamePhase.Title;
                Invalidate();
                return;
            }

            if (engine.Phase == GamePhase.GameOver)
            {
                if (e.KeyCode == Keys.R || e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                {
                    engine.StartRun(engine.Mode);
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.C)
                {
                    CopyScoreCardToClipboard();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    engine.Phase = GamePhase.Title;
                }
                Invalidate();
            }
        }

        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            bool hit = false;
            for (int i = clickZones.Count - 1; i >= 0; i--)
            {
                if (clickZones[i].Key.Contains(e.Location)) { hit = true; break; }
            }
            if (hit != hoveredInteractive)
            {
                hoveredInteractive = hit;
                Cursor = hit ? Cursors.Hand : Cursors.Default;
            }
        }

        private void OnMouseDownHandler(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && engine.Phase == GamePhase.Playing)
            {
                engine.TriggerDash();
                return;
            }

            for (int i = clickZones.Count - 1; i >= 0; i--)
            {
                if (clickZones[i].Key.Contains(e.Location))
                {
                    clickZones[i].Value();
                    Invalidate();
                    return;
                }
            }

            if (engine.Phase == GamePhase.Playing)
            {
                // Click left/right side of screen to steer, or lane target
                float relX = (float)e.X / Math.Max(1, ClientSize.Width);
                if (relX < 0.42f) engine.MoveLane(-1);
                else if (relX > 0.58f) engine.MoveLane(1);
                else engine.TriggerDash();
            }
        }

        private void CopyScoreCardToClipboard()
        {
            try
            {
                using (Bitmap card = ScoreCardRenderer.RenderScoreCard(engine))
                {
                    Clipboard.SetImage(card);
                }
                ShowToast("Copied 1200x630 Score Card PNG to Clipboard!");
            }
            catch (Exception ex)
            {
                ShowToast("Clipboard busy: " + ex.Message);
            }
        }

        private void ShowToast(string msg)
        {
            toastText = msg;
            toastTimer = 2.6f;
        }

        // Maps logical track lane (0..4) + depth y (0..1) into 3D perspective screen pixel coordinates
        private PointF TrackToScreen(float lane, float normY, int w, int h, float shakeX, float shakeY)
        {
            float horizonY = h * 0.21f;
            float bottomY = h * 0.96f;
            float p = Math.Max(0f, Math.Min(1.25f, normY));
            // Quadratic perspective curve so distant obstacles speed up cleanly as they approach
            float persp = 0.22f + 0.78f * (p * 0.45f + p * p * 0.55f);
            float roadHalfW = (w * 0.46f) * persp;
            float centerX = w * 0.5f + shakeX;
            float y = horizonY + (bottomY - horizonY) * p + shakeY;

            float laneNorm = (lane - 2.0f) / 2.25f; // spans [-0.89 .. +0.89] inside road edges
            return new PointF(centerX + laneNorm * roadHalfW, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            clickZones.Clear();
            int w = Math.Max(320, ClientSize.Width);
            int h = Math.Max(240, ClientSize.Height);
            NeonTheme th = engine.Theme;

            float shakeX = 0f, shakeY = 0f;
            if (engine.ShakeTrauma > 0.01f)
            {
                float mag = engine.ShakeTrauma * engine.ShakeTrauma * S(12);
                int tick = Environment.TickCount;
                shakeX = (float)Math.Sin(tick * 0.73) * mag;
                shakeY = (float)Math.Cos(tick * 0.91) * mag;
            }

            // 1. Sky gradient + retro synth sun horizon
            using (LinearGradientBrush sky = new LinearGradientBrush(new Rectangle(0, 0, w, h), th.BgTop, th.BgBottom, 90f))
            {
                g.FillRectangle(sky, 0, 0, w, h);
            }

            float horizonY = h * 0.21f + shakeY;
            float sunR = Math.Min(w, h) * 0.14f;
            float sunCx = w * 0.5f + shakeX * 0.4f;
            float sunCy = horizonY - sunR * 0.22f;
            using (LinearGradientBrush sunBr = new LinearGradientBrush(
                new RectangleF(sunCx - sunR, sunCy - sunR, sunR * 2, sunR * 2),
                th.Gold, th.Secondary, 90f))
            {
                g.FillEllipse(sunBr, sunCx - sunR, sunCy - sunR, sunR * 2, sunR * 2);
            }
            // Horizon scanline slices through lower half of sun
            using (SolidBrush cutBr = new SolidBrush(th.BgTop))
            {
                for (int sl = 0; sl < 5; sl++)
                {
                    float sy = sunCy + sunR * (0.12f + sl * 0.17f);
                    float sh = Math.Max(2f, sunR * (0.04f + sl * 0.012f));
                    g.FillRectangle(cutBr, sunCx - sunR - 4, sy, sunR * 2 + 8, sh);
                }
            }

            // Floor dark backdrop below horizon
            using (SolidBrush floorBr = new SolidBrush(Color.FromArgb(228, 9, 11, 22)))
            {
                g.FillRectangle(floorBr, 0, horizonY, w, h - horizonY);
            }

            // 2. Perspective cyber highway lanes + scrolling cross-ribs
            PointF topL = TrackToScreen(-0.55f, 0f, w, h, shakeX, shakeY);
            PointF topR = TrackToScreen(4.55f, 0f, w, h, shakeX, shakeY);
            PointF botL = TrackToScreen(-0.55f, 1.0f, w, h, shakeX, shakeY);
            PointF botR = TrackToScreen(4.55f, 1.0f, w, h, shakeX, shakeY);
            using (SolidBrush roadBr = new SolidBrush(Color.FromArgb(14, 18, 36)))
            {
                g.FillPolygon(roadBr, new PointF[] { topL, topR, botR, botL });
            }

            using (Pen lanePen = new Pen(Color.FromArgb(70, th.Primary), 1.5f))
            using (Pen edgePen = new Pen(th.Secondary, 2.5f))
            {
                for (int l = 0; l <= GameEngine.LaneCount; l++)
                {
                    float sep = l - 0.5f;
                    PointF a = TrackToScreen(sep, 0f, w, h, shakeX, shakeY);
                    PointF b = TrackToScreen(sep, 1.0f, w, h, shakeX, shakeY);
                    g.DrawLine((l == 0 || l == GameEngine.LaneCount) ? edgePen : lanePen, a, b);
                }
            }

            using (Pen gridPen = new Pen(th.GridColor, 1.2f))
            {
                for (int r = 0; r < 10; r++)
                {
                    float yNorm = ((r / 10.0f) + engine.ScrollOffset * 0.1f) % 1.0f;
                    PointF lPt = TrackToScreen(-0.55f, yNorm, w, h, shakeX, shakeY);
                    PointF rPt = TrackToScreen(4.55f, yNorm, w, h, shakeX, shakeY);
                    g.DrawLine(gridPen, lPt, rPt);
                }
            }

            // Horizon neon strip
            using (Pen hPen = new Pen(th.Primary, 2.2f))
            {
                g.DrawLine(hPen, 0, horizonY, w, horizonY);
            }

            // 3. Draw Track Entities sorted far -> near
            List<TrackEntity> sorted = new List<TrackEntity>(engine.Entities);
            sorted.Sort((a, b) => a.Y.CompareTo(b.Y));
            foreach (TrackEntity ent in sorted)
            {
                if (ent.CollectedOrCleared || ent.Y < 0.01f) continue;
                PointF pt = TrackToScreen(ent.Lane, ent.Y, w, h, shakeX, shakeY);
                float sc = 0.25f + 0.75f * Math.Max(0f, Math.Min(1.0f, ent.Y));
                if (ent.Kind == EntityKind.Barrier)
                {
                    float bw = S(82) * sc;
                    float bh = S(26) * sc;
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(70, th.Secondary)))
                    using (SolidBrush body = new SolidBrush(th.Secondary))
                    using (Pen core = new Pen(Color.White, Math.Max(1.2f, 2.2f * sc)))
                    {
                        g.FillRectangle(glow, pt.X - bw * 0.62f, pt.Y - bh * 0.7f, bw * 1.24f, bh * 1.4f);
                        g.FillRectangle(body, pt.X - bw * 0.5f, pt.Y - bh * 0.5f, bw, bh);
                        g.DrawRectangle(core, pt.X - bw * 0.5f, pt.Y - bh * 0.5f, bw, bh);
                    }
                }
                else if (ent.Kind == EntityKind.Orb)
                {
                    float r = S(18) * sc;
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(80, th.Primary)))
                    using (SolidBrush fill = new SolidBrush(th.Primary))
                    using (SolidBrush inner = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(glow, pt.X - r * 1.55f, pt.Y - r * 1.55f, r * 3.1f, r * 3.1f);
                        g.FillEllipse(fill, pt.X - r, pt.Y - r, r * 2, r * 2);
                        g.FillEllipse(inner, pt.X - r * 0.45f, pt.Y - r * 0.45f, r * 0.9f, r * 0.9f);
                    }
                }
                else if (ent.Kind == EntityKind.Shield)
                {
                    float r = S(21) * sc;
                    PointF[] diamond = new PointF[]
                    {
                        new PointF(pt.X, pt.Y - r),
                        new PointF(pt.X + r, pt.Y),
                        new PointF(pt.X, pt.Y + r),
                        new PointF(pt.X - r, pt.Y)
                    };
                    using (SolidBrush fill = new SolidBrush(th.Gold))
                    using (Pen rim = new Pen(Color.White, 2f))
                    {
                        g.FillPolygon(fill, diamond);
                        g.DrawPolygon(rim, diamond);
                    }
                }
            }

            // 4. Exhaust Trail & Player Chevron Ship
            if (engine.Phase != GamePhase.GameOver)
            {
                for (int t = 0; t < engine.TrailLanes.Count; t++)
                {
                    float ty = GameEngine.PlayerY + 0.025f + t * 0.014f;
                    PointF tp = TrackToScreen(engine.TrailLanes[t], ty, w, h, shakeX, shakeY);
                    int alpha = Math.Max(0, 140 - t * 10);
                    float rad = S(12 - t / 2);
                    using (SolidBrush tb = new SolidBrush(Color.FromArgb(alpha, engine.DashActiveTimer > 0f ? th.Gold : th.Primary)))
                    {
                        g.FillEllipse(tb, tp.X - rad, tp.Y - rad * 0.45f, rad * 2, rad * 0.9f);
                    }
                }

                bool blinkSkip = engine.InvulnTimer > 0f && ((int)(engine.InvulnTimer * 18) % 2 == 0) && engine.DashActiveTimer <= 0f;
                if (!blinkSkip)
                {
                    DrawPlayerShip(g, w, h, shakeX, shakeY, th);
                }
            }

            // 5. Particles & Floating Popups
            foreach (Particle p in engine.Particles)
            {
                PointF pp = TrackToScreen(p.X, p.Y, w, h, shakeX, shakeY);
                int alpha = Math.Max(0, Math.Min(255, (int)(255 * (p.Life / p.MaxLife))));
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(alpha, p.Tint)))
                {
                    float sz = p.Size * scale;
                    g.FillEllipse(pb, pp.X - sz * 0.5f, pp.Y - sz * 0.5f, sz, sz);
                }
            }

            using (Font popFont = new Font("Segoe UI", 13f, FontStyle.Bold))
            {
                foreach (FloatingPopup f in engine.Popups)
                {
                    PointF fp = TrackToScreen(f.NormX, f.NormY, w, h, shakeX, shakeY);
                    int alpha = Math.Max(0, Math.Min(255, (int)(255 * (f.Life / f.MaxLife))));
                    using (SolidBrush tb = new SolidBrush(Color.FromArgb(alpha, f.Tint)))
                    {
                        SizeF ts = g.MeasureString(f.Text, popFont);
                        g.DrawString(f.Text, popFont, tb, fp.X - ts.Width * 0.5f, fp.Y - ts.Height * 0.5f);
                    }
                }
            }

            // 6. Top HUD Bar
            DrawHud(g, w, h, th);

            // 7. Overlays (Title, Paused, GameOver)
            if (engine.Phase == GamePhase.Title) DrawTitleOverlay(g, w, h, th);
            else if (engine.Phase == GamePhase.Paused) DrawPausedOverlay(g, w, h, th);
            else if (engine.Phase == GamePhase.GameOver) DrawGameOverOverlay(g, w, h, th);

            // 8. Toast Notification
            if (toastTimer > 0f && !string.IsNullOrEmpty(toastText))
            {
                using (Font tf = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                {
                    SizeF sz = g.MeasureString(toastText, tf);
                    float rx = (w - sz.Width) * 0.5f - S(16);
                    float ry = h - S(64);
                    RectangleF pill = new RectangleF(rx, ry, sz.Width + S(32), sz.Height + S(16));
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(230, 14, 24, 42)))
                    using (Pen pp = new Pen(th.Primary, 1.5f))
                    using (SolidBrush tb = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(pb, pill);
                        g.DrawRectangle(pp, pill.X, pill.Y, pill.Width, pill.Height);
                        g.DrawString(toastText, tf, tb, rx + S(16), ry + S(8));
                    }
                }
            }
        }

        private void DrawPlayerShip(Graphics g, int w, int h, float shakeX, float shakeY, NeonTheme th)
        {
            PointF pt = TrackToScreen(engine.SmoothLane, GameEngine.PlayerY, w, h, shakeX, shakeY);
            float shipW = S(40);
            float shipH = S(34);

            GraphicsState st = g.Save();
            g.TranslateTransform(pt.X, pt.Y);
            g.RotateTransform(engine.ShipTilt);

            if (engine.HasShield)
            {
                using (Pen sp = new Pen(Color.FromArgb(190, th.Gold), 2.5f))
                {
                    g.DrawEllipse(sp, -shipW * 0.92f, -shipH * 0.92f, shipW * 1.84f, shipH * 1.84f);
                }
            }

            PointF[] outer = new PointF[]
            {
                new PointF(0, -shipH),
                new PointF(shipW, shipH * 0.6f),
                new PointF(0, shipH * 0.16f),
                new PointF(-shipW, shipH * 0.6f)
            };
            Color hullCol = engine.DashActiveTimer > 0f ? th.Gold : th.Primary;
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(90, hullCol)))
            using (SolidBrush body = new SolidBrush(Color.FromArgb(22, 32, 54)))
            using (Pen edge = new Pen(hullCol, 3f))
            using (SolidBrush core = new SolidBrush(hullCol))
            {
                g.FillEllipse(glow, -shipW * 1.15f, -shipH * 1.1f, shipW * 2.3f, shipH * 2.0f);
                g.FillPolygon(body, outer);
                g.DrawPolygon(edge, outer);
                PointF[] inner = new PointF[]
                {
                    new PointF(0, -shipH * 0.55f),
                    new PointF(shipW * 0.45f, shipH * 0.35f),
                    new PointF(0, shipH * 0.08f),
                    new PointF(-shipW * 0.45f, shipH * 0.35f)
                };
                g.FillPolygon(core, inner);
            }
            g.Restore(st);
        }

        private void DrawHud(Graphics g, int w, int h, NeonTheme th)
        {
            using (SolidBrush hudBg = new SolidBrush(Color.FromArgb(195, 10, 12, 22)))
            using (Pen line = new Pen(Color.FromArgb(65, th.Primary), 1f))
            {
                g.FillRectangle(hudBg, 0, 0, w, S(68));
                g.DrawLine(line, 0, S(68), w, S(68));
            }

            using (Font fNum = new Font("Segoe UI", 20f, FontStyle.Bold))
            using (Font fSub = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Font fBtn = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (SolidBrush wht = new SolidBrush(Color.White))
            using (SolidBrush pri = new SolidBrush(th.Primary))
            using (SolidBrush sec = new SolidBrush(th.Secondary))
            using (SolidBrush gld = new SolidBrush(th.Gold))
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(170, 185, 205)))
            {
                g.DrawString(engine.Score.ToString("N0"), fNum, wht, S(24), S(10));
                g.DrawString("BEST " + engine.GetCurrentModeBest().ToString("N0"), fSub, dim, S(26), S(44));

                // Center status: Blitz timer OR Sector + Combo
                string centerTop = engine.Mode == GameMode.Blitz60
                    ? string.Format("TIME LEFT: {0:0.0}s", engine.TimeRemainingSec)
                    : engine.GetSectorName();
                SizeF cSz = g.MeasureString(centerTop, fSub);
                g.DrawString(centerTop, fSub, engine.Mode == GameMode.Blitz60 ? gld : pri, (w - cSz.Width) * 0.5f, S(12));

                string comboStr = string.Format("{0}x COMBO", engine.Combo);
                SizeF cmSz = g.MeasureString(comboStr, fNum);
                g.DrawString(comboStr, fNum, engine.Combo >= 5 ? gld : (engine.Combo > 1 ? sec : dim), (w - cmSz.Width) * 0.5f, S(28));

                // Right: Dash bar + Mute pill + Pause pill
                int barW = S(160);
                int barX = w - barW - S(204);
                int barY = S(28);
                g.DrawString(engine.DashCharge >= 0.99f ? "PHASE DASH READY [SPACE]" : "CHARGING DASH...", fSub, engine.DashCharge >= 0.99f ? pri : dim, barX, S(8));
                using (SolidBrush barBg = new SolidBrush(Color.FromArgb(30, 40, 66)))
                using (SolidBrush barFill = new SolidBrush(engine.DashCharge >= 0.99f ? th.Primary : th.Secondary))
                {
                    g.FillRectangle(barBg, barX, barY, barW, S(12));
                    g.FillRectangle(barFill, barX, barY, (int)(barW * Math.Min(1.0f, engine.DashCharge)), S(12));
                }

                DrawMiniButton(g, w - S(148), S(16), S(60), S(34), SynthAudio.Muted ? "MUTE" : "SFX", th, fBtn, () => engine.ToggleMute());
                DrawMiniButton(g, w - S(80), S(16), S(60), S(34), engine.Phase == GamePhase.Paused ? "PLAY" : "MENU", th, fBtn, () =>
                {
                    if (engine.Phase == GamePhase.Playing) engine.Phase = GamePhase.Paused;
                    else if (engine.Phase == GamePhase.Paused) engine.Phase = GamePhase.Title;
                });
            }
        }

        private void DrawTitleOverlay(Graphics g, int w, int h, NeonTheme th)
        {
            using (SolidBrush scrim = new SolidBrush(Color.FromArgb(145, 8, 10, 20)))
            {
                g.FillRectangle(scrim, 0, S(68), w, h - S(68));
            }

            int cardW = Math.Min(w - S(60), S(660));
            int cardH = S(470);
            int cx = (w - cardW) / 2;
            int cy = (h - S(68) - cardH) / 2 + S(68);

            using (SolidBrush card = new SolidBrush(Color.FromArgb(235, 14, 18, 34)))
            using (Pen border = new Pen(th.Primary, 2.2f))
            {
                g.FillRectangle(card, cx, cy, cardW, cardH);
                g.DrawRectangle(border, cx, cy, cardW, cardH);
            }

            using (Font fTitle = new Font("Segoe UI", 34f, FontStyle.Bold))
            using (Font fTag = new Font("Segoe UI", 11f))
            using (Font fSec = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (Font fBtn = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush wht = new SolidBrush(Color.White))
            using (SolidBrush pri = new SolidBrush(th.Primary))
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(180, 195, 215)))
            {
                string ttl = "NEONPULSE";
                SizeF tSz = g.MeasureString(ttl, fTitle);
                g.DrawString(ttl, fTitle, wht, cx + (cardW - tSz.Width) * 0.5f, cy + S(24));

                string sub = "60-second synthwave reflex arcade · 100% offline · zero ads";
                SizeF sSz = g.MeasureString(sub, fTag);
                g.DrawString(sub, fTag, pri, cx + (cardW - sSz.Width) * 0.5f, cy + S(84));

                // Mode selector row
                g.DrawString("SELECT MODE:", fSec, dim, cx + S(32), cy + S(124));
                int mw = (cardW - S(84)) / 3;
                DrawChoiceButton(g, cx + S(32), cy + S(150), mw, S(58), "1. Endless Arcade", "Speed climbs infinitely", engine.Mode == GameMode.Endless, th, fBtn, fTag, () => engine.Mode = GameMode.Endless);
                DrawChoiceButton(g, cx + S(42) + mw, cy + S(150), mw, S(58), "2. Daily Seed", "Today's exact course", engine.Mode == GameMode.DailySeed, th, fBtn, fTag, () => engine.Mode = GameMode.DailySeed);
                DrawChoiceButton(g, cx + S(52) + mw * 2, cy + S(150), mw, S(58), "3. 60s Blitz", "Sprint high-score rush", engine.Mode == GameMode.Blitz60, th, fBtn, fTag, () => engine.Mode = GameMode.Blitz60);

                // Theme selector row
                g.DrawString("NEON THEME (EARNED BY SKILL):", fSec, dim, cx + S(32), cy + S(226));
                int tw = (cardW - S(94)) / 4;
                for (int i = 0; i < ThemeCatalog.All.Length; i++)
                {
                    NeonTheme nt = ThemeCatalog.All[i];
                    bool unlocked = engine.Stats.IsThemeUnlocked(nt.Id);
                    bool active = (engine.Theme.Id == nt.Id);
                    int tx = cx + S(32) + i * (tw + S(10));
                    string hint = unlocked ? (active ? "Equipped" : "Click to use") : nt.UnlockHint;
                    DrawChoiceButton(g, tx, cy + S(252), tw, S(58), nt.Name, hint, active, unlocked ? nt : th, fBtn, fTag, () =>
                    {
                        if (unlocked) engine.SelectTheme(nt.Id);
                        else ShowToast("Locked: " + nt.UnlockHint);
                    }, !unlocked);
                }

                // Controls summary
                string ctrls = "Controls: A / D or Left / Right to switch lanes · SPACE to Phase Dash · Close calls boost Combo!";
                SizeF cSz = g.MeasureString(ctrls, fTag);
                g.DrawString(ctrls, fTag, dim, cx + (cardW - cSz.Width) * 0.5f, cy + S(334));

                // Launch CTA button
                DrawCtaButton(g, cx + (cardW - S(280)) / 2, cy + S(380), S(280), S(54), "LAUNCH RUN  [SPACE]", th.Primary, Color.FromArgb(10, 14, 24), fBtn, () => engine.StartRun(engine.Mode));
            }
        }

        private void DrawPausedOverlay(Graphics g, int w, int h, NeonTheme th)
        {
            using (SolidBrush scrim = new SolidBrush(Color.FromArgb(170, 8, 10, 20)))
            {
                g.FillRectangle(scrim, 0, S(68), w, h - S(68));
            }
            int cw = S(360), ch = S(260);
            int cx = (w - cw) / 2, cy = (h - ch) / 2;
            using (SolidBrush card = new SolidBrush(Color.FromArgb(240, 14, 18, 34)))
            using (Pen border = new Pen(th.Primary, 2f))
            {
                g.FillRectangle(card, cx, cy, cw, ch);
                g.DrawRectangle(border, cx, cy, cw, ch);
            }
            using (Font fH = new Font("Segoe UI", 22f, FontStyle.Bold))
            using (Font fBtn = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush wht = new SolidBrush(Color.White))
            {
                g.DrawString("RUN PAUSED", fH, wht, cx + S(86), cy + S(24));
                DrawCtaButton(g, cx + S(40), cy + S(88), cw - S(80), S(44), "Resume  [ESC]", th.Primary, Color.FromArgb(10, 14, 24), fBtn, () => engine.Phase = GamePhase.Playing);
                DrawMiniButton(g, cx + S(40), cy + S(144), cw - S(80), S(40), "Restart Run  [R]", th, fBtn, () => engine.StartRun(engine.Mode));
                DrawMiniButton(g, cx + S(40), cy + S(194), cw - S(80), S(40), "Main Menu  [Q]", th, fBtn, () => engine.Phase = GamePhase.Title);
            }
        }

        private void DrawGameOverOverlay(Graphics g, int w, int h, NeonTheme th)
        {
            using (SolidBrush scrim = new SolidBrush(Color.FromArgb(175, 8, 10, 20)))
            {
                g.FillRectangle(scrim, 0, S(68), w, h - S(68));
            }

            int cw = Math.Min(w - S(60), S(560));
            int ch = S(420);
            int cx = (w - cw) / 2;
            int cy = (h - S(68) - ch) / 2 + S(68);

            using (SolidBrush card = new SolidBrush(Color.FromArgb(242, 14, 18, 34)))
            using (Pen border = new Pen(th.Secondary, 2.2f))
            {
                g.FillRectangle(card, cx, cy, cw, ch);
                g.DrawRectangle(border, cx, cy, cw, ch);
            }

            using (Font fHead = new Font("Segoe UI", 22f, FontStyle.Bold))
            using (Font fBig = new Font("Segoe UI", 44f, FontStyle.Bold))
            using (Font fLbl = new Font("Segoe UI", 10.5f))
            using (Font fVal = new Font("Segoe UI", 16f, FontStyle.Bold))
            using (Font fBtn = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (SolidBrush wht = new SolidBrush(Color.White))
            using (SolidBrush pri = new SolidBrush(th.Primary))
            using (SolidBrush sec = new SolidBrush(th.Secondary))
            using (SolidBrush gld = new SolidBrush(th.Gold))
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(175, 190, 210)))
            {
                string head = engine.Mode == GameMode.Blitz60 && engine.TimeRemainingSec <= 0.01 ? "BLITZ COMPLETE!" : "GRID IMPACT";
                g.DrawString(head, fHead, sec, cx + S(32), cy + S(24));
                if (engine.NewBestAchieved)
                {
                    g.DrawString("★ NEW BEST!", fBtn, gld, cx + cw - S(138), cy + S(34));
                }

                g.DrawString(engine.Score.ToString("N0"), fBig, wht, cx + S(28), cy + S(64));
                g.DrawString("BEST IN MODE: " + engine.GetCurrentModeBest().ToString("N0"), fLbl, pri, cx + S(34), cy + S(142));

                if (!string.IsNullOrEmpty(engine.NewlyUnlockedThemeName))
                {
                    g.DrawString("UNLOCKED NEW THEME: " + engine.NewlyUnlockedThemeName.ToUpperInvariant() + "!", fBtn, gld, cx + S(34), cy + S(168));
                }

                // 3 Stat Tiles
                int tw = (cw - S(84)) / 3;
                int sy = cy + S(202);
                DrawStatBox(g, cx + S(32), sy, tw, S(86), "MAX COMBO", engine.BestComboThisRun + "x", sec, fLbl, fVal, dim);
                DrawStatBox(g, cx + S(42) + tw, sy, tw, S(86), "SURVIVED", engine.ElapsedSec.ToString("0.0") + "s", pri, fLbl, fVal, dim);
                DrawStatBox(g, cx + S(52) + tw * 2, sy, tw, S(86), "CLOSE CALLS", engine.RunNearMisses.ToString(), gld, fLbl, fVal, dim);

                // Action Buttons
                int bw = (cw - S(84)) / 2;
                int by = cy + S(312);
                DrawCtaButton(g, cx + S(32), by, bw, S(48), "PLAY AGAIN  [R]", th.Primary, Color.FromArgb(10, 14, 24), fBtn, () => engine.StartRun(engine.Mode));
                DrawCtaButton(g, cx + S(52) + bw, by, bw, S(48), "COPY SCORE CARD  [C]", th.Secondary, Color.White, fBtn, () => CopyScoreCardToClipboard());

                DrawMiniButton(g, cx + S(32), cy + S(372), cw - S(64), S(34), "Back to Mode & Theme Select  [ESC]", th, fBtn, () => engine.Phase = GamePhase.Title);
            }
        }

        private void DrawStatBox(Graphics g, int x, int y, int w, int h, string lbl, string val, Brush vb, Font fl, Font fv, Brush dl)
        {
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(24, 30, 56)))
            using (Pen br = new Pen(Color.FromArgb(60, 255, 255, 255), 1f))
            {
                g.FillRectangle(bg, x, y, w, h);
                g.DrawRectangle(br, x, y, w, h);
            }
            g.DrawString(lbl, fl, dl, x + S(12), y + S(14));
            g.DrawString(val, fv, vb, x + S(12), y + S(40));
        }

        private void DrawChoiceButton(Graphics g, int x, int y, int w, int h, string title, string sub, bool selected, NeonTheme th, Font fT, Font fS, Action onClick, bool locked = false)
        {
            RectangleF rect = new RectangleF(x, y, w, h);
            clickZones.Add(new KeyValuePair<RectangleF, Action>(rect, onClick));
            Color bgCol = selected ? Color.FromArgb(30, 52, 78) : Color.FromArgb(18, 22, 42);
            Color bdCol = selected ? th.Primary : Color.FromArgb(55, 70, 100);
            using (SolidBrush bg = new SolidBrush(bgCol))
            using (Pen bd = new Pen(bdCol, selected ? 2f : 1f))
            using (SolidBrush tb = new SolidBrush(locked ? Color.FromArgb(135, 145, 165) : Color.White))
            using (SolidBrush sb = new SolidBrush(selected ? th.Primary : Color.FromArgb(145, 160, 185)))
            {
                g.FillRectangle(bg, rect);
                g.DrawRectangle(bd, x, y, w, h);
                g.DrawString(title, fT, tb, x + S(10), y + S(9));
                g.DrawString(sub, fS, sb, x + S(10), y + S(32));
            }
        }

        private void DrawCtaButton(Graphics g, int x, int y, int w, int h, string text, Color fill, Color fg, Font f, Action onClick)
        {
            RectangleF rect = new RectangleF(x, y, w, h);
            clickZones.Add(new KeyValuePair<RectangleF, Action>(rect, onClick));
            using (SolidBrush bg = new SolidBrush(fill))
            using (SolidBrush tb = new SolidBrush(fg))
            {
                g.FillRectangle(bg, rect);
                SizeF sz = g.MeasureString(text, f);
                g.DrawString(text, f, tb, x + (w - sz.Width) * 0.5f, y + (h - sz.Height) * 0.5f);
            }
        }

        private void DrawMiniButton(Graphics g, int x, int y, int w, int h, string text, NeonTheme th, Font f, Action onClick)
        {
            RectangleF rect = new RectangleF(x, y, w, h);
            clickZones.Add(new KeyValuePair<RectangleF, Action>(rect, onClick));
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(22, 28, 50)))
            using (Pen bd = new Pen(Color.FromArgb(90, th.Primary), 1f))
            using (SolidBrush tb = new SolidBrush(Color.White))
            {
                g.FillRectangle(bg, rect);
                g.DrawRectangle(bd, x, y, w, h);
                SizeF sz = g.MeasureString(text, f);
                g.DrawString(text, f, tb, x + (w - sz.Width) * 0.5f, y + (h - sz.Height) * 0.5f);
            }
        }
    }
}
