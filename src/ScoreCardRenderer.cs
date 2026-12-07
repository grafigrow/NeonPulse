using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace NeonPulse
{
    public static class ScoreCardRenderer
    {
        public static Bitmap RenderScoreCard(GameEngine eng)
        {
            int w = 1200;
            int h = 630;
            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(0, 0, w, h),
                    eng.Theme.BgTop, eng.Theme.BgBottom, 135f))
                {
                    g.FillRectangle(bg, 0, 0, w, h);
                }

                // Grid accent lines
                using (Pen gp = new Pen(Color.FromArgb(45, eng.Theme.Primary), 1f))
                {
                    for (int x = 0; x <= w; x += 60) g.DrawLine(gp, x, 0, x, h);
                    for (int y = 0; y <= h; y += 60) g.DrawLine(gp, 0, y, w, y);
                }

                // Border glow
                using (Pen bp = new Pen(eng.Theme.Primary, 4f))
                {
                    g.DrawRectangle(bp, 28, 28, w - 56, h - 56);
                }

                using (Font fBrand = new Font("Segoe UI", 24f, FontStyle.Bold))
                using (Font fSub = new Font("Segoe UI", 16f, FontStyle.Bold))
                using (Font fScore = new Font("Segoe UI", 92f, FontStyle.Bold))
                using (Font fLabel = new Font("Segoe UI", 15f))
                using (Font fStat = new Font("Segoe UI", 28f, FontStyle.Bold))
                using (SolidBrush brPri = new SolidBrush(eng.Theme.Primary))
                using (SolidBrush brSec = new SolidBrush(eng.Theme.Secondary))
                using (SolidBrush brGold = new SolidBrush(eng.Theme.Gold))
                using (SolidBrush brWht = new SolidBrush(Color.White))
                using (SolidBrush brDim = new SolidBrush(Color.FromArgb(180, 195, 215)))
                {
                    g.DrawString("NEONPULSE BY GRAFIGROW", fBrand, brPri, 72, 66);
                    string modeLabel = eng.Mode == GameMode.DailySeed
                        ? "DAILY CHALLENGE · " + DateTime.Now.ToString("MMM dd, yyyy").ToUpperInvariant()
                        : (eng.Mode == GameMode.Blitz60 ? "60s BLITZ TIME ATTACK" : "ENDLESS ARCADE RUN");
                    g.DrawString(modeLabel + " · " + eng.Theme.Name.ToUpperInvariant(), fSub, brSec, 74, 114);

                    if (eng.NewBestAchieved)
                    {
                        g.DrawString("★ NEW PERSONAL BEST", fSub, brGold, 840, 74);
                    }

                    g.DrawString(eng.Score.ToString("N0"), fScore, brWht, 66, 175);
                    g.DrawString("FINAL SCORE", fLabel, brDim, 76, 315);

                    DrawStatPill(g, 72, 385, 240, 145, "MAX COMBO", eng.BestComboThisRun + "x", brSec, fLabel, fStat, brDim);
                    DrawStatPill(g, 340, 385, 240, 145, "SURVIVED", eng.ElapsedSec.ToString("0.0") + "s", brPri, fLabel, fStat, brDim);
                    DrawStatPill(g, 608, 385, 240, 145, "CLOSE CALLS", eng.RunNearMisses.ToString(), brGold, fLabel, fStat, brDim);
                    DrawStatPill(g, 876, 385, 250, 145, "ORBS / SHREDS", eng.RunOrbs + " / " + eng.RunShreds, brWht, fLabel, fStat, brDim);

                    g.DrawString("Free & 100% Offline Windows Arcade · grafigrow.github.io/NeonPulse", fLabel, brDim, 72, 558);
                }
            }
            return bmp;
        }

        private static void DrawStatPill(Graphics g, int x, int y, int w, int h, string label, string val, Brush valBrush, Font fLbl, Font fVal, Brush lblBrush)
        {
            using (SolidBrush card = new SolidBrush(Color.FromArgb(180, 14, 18, 36)))
            using (Pen border = new Pen(Color.FromArgb(75, 255, 255, 255), 1.5f))
            {
                g.FillRectangle(card, x, y, w, h);
                g.DrawRectangle(border, x, y, w, h);
            }
            g.DrawString(label, fLbl, lblBrush, x + 20, y + 22);
            g.DrawString(val, fVal, valBrush, x + 20, y + 66);
        }
    }
}
