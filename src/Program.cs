using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NeonPulse
{
    static class Program
    {
        private const string MutexName = "Local\\NeonPulse_SingleInstance_Mutex_894215";

        [STAThread]
        static void Main(string[] args)
        {
            bool selfTest = false;
            int showcaseStage = -1;
            bool fullScreen = false;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--selftest", StringComparison.OrdinalIgnoreCase)) selfTest = true;
                    else if (string.Equals(args[i], "--fullscreen", StringComparison.OrdinalIgnoreCase)) fullScreen = true;
                    else if (string.Equals(args[i], "--showcase", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        int.TryParse(args[++i], out showcaseStage);
                    }
                }
            }

            if (selfTest)
            {
                Environment.ExitCode = RunSelfTest();
                Console.Out.Flush();
                return;
            }

            NativeMethods.EnableHighDpi();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool createdNew = false;
            Mutex mutex = null;
            try { mutex = new Mutex(true, MutexName, out createdNew); }
            catch { createdNew = true; }

            if (!createdNew && mutex != null)
            {
                return;
            }

            GameMainForm form = new GameMainForm(null);
            if (fullScreen)
            {
                form.FormBorderStyle = FormBorderStyle.None;
                form.WindowState = FormWindowState.Maximized;
                form.TopMost = true;
            }
            if (showcaseStage >= 0) form.FreezeForShowcase(showcaseStage);
            Application.Run(form);

            if (mutex != null)
            {
                try { mutex.ReleaseMutex(); } catch { }
                mutex.Dispose();
            }
        }

        private static int RunSelfTest()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "NeonPulse_SelfTest_" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                SynthAudio.Initialize();
                GameEngine eng = new GameEngine(tmp);
                eng.SeedDeterministicRunForTest(42, GameMode.Endless);

                // 1. Deterministic movement, dash, near-miss, orb pickup, and shred checks
                eng.Entities.Clear();
                eng.Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = 2, Y = GameEngine.PlayerY - 0.01f });
                eng.Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 1, Y = GameEngine.PlayerY + 0.038f });
                eng.Step(0.03f);
                bool orbAndNearMissOk = (eng.RunOrbs == 1 && eng.RunNearMisses == 1 && eng.Combo >= 2);

                // 2. Phase Dash Barrier Shred
                eng.DashCharge = 1.0f;
                bool dashed = eng.TriggerDash();
                eng.Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 2, Y = GameEngine.PlayerY - 0.01f });
                eng.Step(0.02f);
                bool shredOk = dashed && (eng.RunShreds == 1) && (eng.Phase == GamePhase.Playing);

                // 3. Score + Theme Unlock + Save/Load round-trip + ScoreCard PNG render
                eng.Score = 1800;
                eng.BestComboThisRun = 9;
                eng.ElapsedSec = 65.0;
                eng.EndRun(false);

                PlayerStats reloaded = StatsStore.Load(tmp);
                bool statsPersistOk = (reloaded.BestEndless >= 1800 && reloaded.IsThemeUnlocked("solar") && reloaded.IsThemeUnlocked("venom") && reloaded.IsThemeUnlocked("ultra"));

                bool cardOk = false;
                using (Bitmap card = ScoreCardRenderer.RenderScoreCard(eng))
                {
                    cardOk = (card.Width == 1200 && card.Height == 630);
                }

                // 4. Blitz60 mode timer exhaustion check
                eng.SeedDeterministicRunForTest(99, GameMode.Blitz60);
                eng.TimeRemainingSec = 0.01;
                eng.Step(0.03f);
                bool blitzEndOk = (eng.Phase == GamePhase.GameOver);

                Console.WriteLine("SELFTEST orb_and_nearmiss=" + orbAndNearMissOk);
                Console.WriteLine("SELFTEST dash_shred=" + shredOk);
                Console.WriteLine("SELFTEST stats_persist_and_unlocks=" + statsPersistOk);
                Console.WriteLine("SELFTEST scorecard_1200x630=" + cardOk);
                Console.WriteLine("SELFTEST blitz60_timer_end=" + blitzEndOk);

                bool pass = orbAndNearMissOk && shredOk && statsPersistOk && cardOk && blitzEndOk;
                Console.WriteLine("SELFTEST verdict=" + (pass ? "PASS" : "FAIL"));
                return pass ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SELFTEST error=" + ex.Message);
                return 1;
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}
