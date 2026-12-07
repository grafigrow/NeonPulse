using System;
using System.Collections.Generic;
using System.Drawing;

namespace NeonPulse
{
    public enum EntityKind
    {
        Barrier = 0,
        Orb = 1,
        Shield = 2
    }

    public class TrackEntity
    {
        public EntityKind Kind;
        public int Lane;
        public float Y;
        public float WidthScale;
        public bool CollectedOrCleared;
        public bool NearMissChecked;
    }

    public class Particle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Life;
        public float MaxLife;
        public float Size;
        public Color Tint;
    }

    public class FloatingPopup
    {
        public string Text;
        public float NormX;
        public float NormY;
        public float Life;
        public float MaxLife;
        public Color Tint;
    }

    public class GameEngine
    {
        public const int LaneCount = 5;
        public const float PlayerY = 0.83f;

        public GameMode Mode = GameMode.Endless;
        public GamePhase Phase = GamePhase.Title;
        public PlayerStats Stats;
        public NeonTheme Theme;

        public int TargetLane = 2;
        public float SmoothLane = 2.0f;
        public float ShipTilt = 0f;

        public int Score = 0;
        public int Combo = 1;
        public int BestComboThisRun = 1;
        public float ComboTimer = 0f;
        public double ElapsedSec = 0;
        public double TimeRemainingSec = 60.0;
        public float Speed = 0.62f;
        public float ScrollOffset = 0f;

        public float DashCharge = 1.0f;
        public float DashActiveTimer = 0f;
        public float InvulnTimer = 0f;
        public float SlowMoTimer = 0f;
        public float ShakeTrauma = 0f;
        public bool HasShield = false;

        public int RunNearMisses = 0;
        public int RunOrbs = 0;
        public int RunShreds = 0;
        public bool NewBestAchieved = false;
        public string NewlyUnlockedThemeName = "";

        public List<TrackEntity> Entities = new List<TrackEntity>();
        public List<Particle> Particles = new List<Particle>();
        public List<FloatingPopup> Popups = new List<FloatingPopup>();
        public List<float> TrailLanes = new List<float>();

        private Random rng;
        private float spawnCooldown = 0f;
        private int waveStep = 0;
        private int slalomLane = 2;
        private int slalomDir = 1;
        private string customStatsPath;

        public GameEngine(string statsPathOverride)
        {
            customStatsPath = statsPathOverride;
            Stats = StatsStore.Load(customStatsPath);
            if (!Stats.IsThemeUnlocked(Stats.SelectedTheme)) Stats.SelectedTheme = "cyber";
            Theme = ThemeCatalog.GetById(Stats.SelectedTheme);
            SynthAudio.Muted = Stats.Muted;
            rng = new Random();
            SeedTitleDemo();
        }

        public void SelectTheme(string themeId)
        {
            if (Stats.IsThemeUnlocked(themeId))
            {
                Stats.SelectedTheme = themeId;
                Theme = ThemeCatalog.GetById(themeId);
                StatsStore.Save(Stats, customStatsPath);
            }
        }

        public void ToggleMute()
        {
            Stats.Muted = !Stats.Muted;
            SynthAudio.Muted = Stats.Muted;
            StatsStore.Save(Stats, customStatsPath);
        }

        public void StartRun(GameMode mode)
        {
            Mode = mode;
            Phase = GamePhase.Playing;
            TargetLane = 2;
            SmoothLane = 2.0f;
            ShipTilt = 0f;

            Score = 0;
            Combo = 1;
            BestComboThisRun = 1;
            ComboTimer = 0f;
            ElapsedSec = 0;
            TimeRemainingSec = 60.0;
            Speed = mode == GameMode.Blitz60 ? 0.72f : 0.62f;
            ScrollOffset = 0f;

            DashCharge = 1.0f;
            DashActiveTimer = 0f;
            InvulnTimer = 0.6f;
            SlowMoTimer = 0f;
            ShakeTrauma = 0f;
            HasShield = false;

            RunNearMisses = 0;
            RunOrbs = 0;
            RunShreds = 0;
            NewBestAchieved = false;
            NewlyUnlockedThemeName = "";

            Entities.Clear();
            Particles.Clear();
            Popups.Clear();
            TrailLanes.Clear();

            waveStep = 0;
            slalomLane = 2;
            slalomDir = 1;
            spawnCooldown = 0.35f;

            if (mode == GameMode.DailySeed)
            {
                int seed = int.Parse(DateTime.Now.ToString("yyyyMMdd"));
                rng = new Random(seed);
            }
            else
            {
                rng = new Random();
            }
        }

        public void SeedDeterministicRunForTest(int seed, GameMode mode)
        {
            StartRun(mode);
            rng = new Random(seed);
        }

        private void SeedTitleDemo()
        {
            Entities.Clear();
            Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 1, Y = 0.34f });
            Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 3, Y = 0.34f });
            Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = 2, Y = 0.48f });
            Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 0, Y = 0.62f });
            Entities.Add(new TrackEntity { Kind = EntityKind.Shield, Lane = 4, Y = 0.56f });
        }

        public void MoveLane(int delta)
        {
            if (Phase != GamePhase.Playing) return;
            int next = Math.Max(0, Math.Min(LaneCount - 1, TargetLane + delta));
            if (next != TargetLane)
            {
                TargetLane = next;
                ShipTilt = delta * 18.0f;
                SynthAudio.PlaySwitch();
                SpawnBurst(SmoothLane, PlayerY, Theme.Primary, 6, 0.35f);
            }
        }

        public void SetTargetLaneDirect(int lane)
        {
            if (Phase != GamePhase.Playing) return;
            int clamped = Math.Max(0, Math.Min(LaneCount - 1, lane));
            if (clamped != TargetLane)
            {
                int dir = clamped > TargetLane ? 1 : -1;
                TargetLane = clamped;
                ShipTilt = dir * 16.0f;
                SynthAudio.PlaySwitch();
            }
        }

        public bool TriggerDash()
        {
            if (Phase != GamePhase.Playing) return false;
            if (DashCharge < 0.99f || DashActiveTimer > 0f) return false;
            DashCharge = 0f;
            DashActiveTimer = 0.34f;
            ShakeTrauma = Math.Min(1.0f, ShakeTrauma + 0.35f);
            SynthAudio.PlayDash();
            SpawnBurst(SmoothLane, PlayerY, Theme.Secondary, 16, 0.7f);
            AddPopup("PHASE DASH!", SmoothLane, PlayerY - 0.08f, Theme.Primary);
            return true;
        }

        public int GetSectorLevel()
        {
            if (ElapsedSec < 18.0) return 1;
            if (ElapsedSec < 38.0) return 2;
            if (ElapsedSec < 62.0) return 3;
            return 4;
        }

        public string GetSectorName()
        {
            int sec = GetSectorLevel();
            if (sec == 1) return "SECTOR 1 · NEON GRID";
            if (sec == 2) return "SECTOR 2 · HYPERDRIVE";
            if (sec == 3) return "SECTOR 3 · OVERCLOCK";
            return "SECTOR 4 · SINGULARITY";
        }

        public void Step(float rawDt)
        {
            if (rawDt > 0.05f) rawDt = 0.05f;
            if (rawDt <= 0f) return;

            UpdateParticlesAndPopups(rawDt);

            if (Phase == GamePhase.Title)
            {
                ScrollOffset = (ScrollOffset + rawDt * 0.45f) % 1.0f;
                SmoothLane = 2.0f + (float)Math.Sin(Environment.TickCount / 750.0) * 0.8f;
                return;
            }
            if (Phase != GamePhase.Playing) return;

            float dt = SlowMoTimer > 0f ? rawDt * 0.45f : rawDt;
            if (SlowMoTimer > 0f) SlowMoTimer = Math.Max(0f, SlowMoTimer - rawDt);
            if (ShakeTrauma > 0f) ShakeTrauma = Math.Max(0f, ShakeTrauma - rawDt * 2.4f);
            if (InvulnTimer > 0f) InvulnTimer = Math.Max(0f, InvulnTimer - rawDt);

            bool dashing = DashActiveTimer > 0f;
            if (DashActiveTimer > 0f)
            {
                DashActiveTimer = Math.Max(0f, DashActiveTimer - rawDt);
                SpawnBurst(SmoothLane, PlayerY + 0.02f, Theme.Primary, 2, 0.25f);
            }
            else
            {
                DashCharge = Math.Min(1.0f, DashCharge + dt * 0.14f);
            }

            ElapsedSec += rawDt;
            if (Mode == GameMode.Blitz60)
            {
                TimeRemainingSec = Math.Max(0.0, TimeRemainingSec - rawDt);
                if (TimeRemainingSec <= 0.0)
                {
                    EndRun(false);
                    return;
                }
            }

            // Speed curve scales briskly without becoming impossible
            float targetSpeed = (Mode == GameMode.Blitz60 ? 0.72f : 0.62f) + (float)Math.Min(0.85, ElapsedSec * 0.0115);
            if (dashing) targetSpeed *= 1.55f;
            Speed = targetSpeed;
            ScrollOffset = (ScrollOffset + dt * Speed * 1.6f) % 1.0f;

            // Distance points
            Score += (int)Math.Ceiling(dt * 42.0 * Speed * Combo);

            // Combo decay window
            if (Combo > 1)
            {
                ComboTimer -= rawDt;
                if (ComboTimer <= 0f)
                {
                    Combo = 1;
                    ComboTimer = 0f;
                }
            }

            // Exponential lane easing + tilt decay
            float laneDiff = TargetLane - SmoothLane;
            SmoothLane += laneDiff * Math.Min(1.0f, rawDt * 18.0f);
            ShipTilt *= Math.Max(0f, 1.0f - rawDt * 10.0f);

            TrailLanes.Insert(0, SmoothLane);
            if (TrailLanes.Count > 14) TrailLanes.RemoveAt(TrailLanes.Count - 1);

            // Spawn wave
            spawnCooldown -= dt * Speed;
            if (spawnCooldown <= 0f)
            {
                SpawnWave();
                float sectorGap = Math.Max(0.24f, 0.44f - (float)Math.Min(0.18, ElapsedSec * 0.0022));
                spawnCooldown = sectorGap;
            }

            // Advance entities & evaluate collisions
            for (int i = Entities.Count - 1; i >= 0; i--)
            {
                TrackEntity ent = Entities[i];
                float prevY = ent.Y;
                ent.Y += dt * Speed;

                if (!ent.CollectedOrCleared)
                {
                    bool yOverlap = ent.Y >= PlayerY - 0.036f && ent.Y <= PlayerY + 0.036f;
                    float dx = Math.Abs(ent.Lane - SmoothLane);

                    if (ent.Kind == EntityKind.Orb || ent.Kind == EntityKind.Shield)
                    {
                        if (yOverlap && dx < 0.62f)
                        {
                            ent.CollectedOrCleared = true;
                            if (ent.Kind == EntityKind.Orb)
                            {
                                RunOrbs++;
                                int pts = 100 * Combo;
                                Score += pts;
                                DashCharge = Math.Min(1.0f, DashCharge + 0.18f);
                                RefreshCombo(false);
                                SynthAudio.PlayOrb();
                                SpawnBurst(ent.Lane, PlayerY, Theme.Primary, 10, 0.45f);
                                AddPopup("+" + pts, ent.Lane, PlayerY - 0.05f, Theme.Primary);
                            }
                            else
                            {
                                HasShield = true;
                                Score += 150;
                                SynthAudio.PlayShield();
                                SpawnBurst(ent.Lane, PlayerY, Theme.Gold, 14, 0.5f);
                                AddPopup("SHIELD UP!", ent.Lane, PlayerY - 0.05f, Theme.Gold);
                            }
                        }
                    }
                    else if (ent.Kind == EntityKind.Barrier)
                    {
                        if (yOverlap && dx < 0.46f)
                        {
                            if (dashing)
                            {
                                ent.CollectedOrCleared = true;
                                RunShreds++;
                                int shredPts = 250 * Combo;
                                Score += shredPts;
                                ShakeTrauma = Math.Min(1.0f, ShakeTrauma + 0.35f);
                                SpawnBurst(ent.Lane, PlayerY, Theme.Secondary, 18, 0.65f);
                                AddPopup("SHRED +" + shredPts, ent.Lane, PlayerY - 0.06f, Theme.Gold);
                            }
                            else if (HasShield)
                            {
                                ent.CollectedOrCleared = true;
                                HasShield = false;
                                InvulnTimer = 0.9f;
                                ShakeTrauma = 0.65f;
                                SynthAudio.PlayCrash();
                                SpawnBurst(SmoothLane, PlayerY, Theme.Gold, 22, 0.7f);
                                AddPopup("SHIELD SAVED!", SmoothLane, PlayerY - 0.06f, Theme.Gold);
                            }
                            else if (InvulnTimer <= 0f)
                            {
                                if (Mode == GameMode.Blitz60)
                                {
                                    ent.CollectedOrCleared = true;
                                    TimeRemainingSec = Math.Max(0.0, TimeRemainingSec - 5.0);
                                    Combo = 1;
                                    ComboTimer = 0f;
                                    InvulnTimer = 1.0f;
                                    ShakeTrauma = 0.75f;
                                    SynthAudio.PlayCrash();
                                    SpawnBurst(SmoothLane, PlayerY, Theme.Secondary, 22, 0.75f);
                                    AddPopup("-5.0s HIT!", SmoothLane, PlayerY - 0.06f, Theme.Secondary);
                                }
                                else
                                {
                                    EndRun(true);
                                    return;
                                }
                            }
                        }
                        else if (!ent.NearMissChecked && prevY < PlayerY + 0.04f && ent.Y >= PlayerY + 0.04f)
                        {
                            ent.NearMissChecked = true;
                            if (dx >= 0.46f && dx <= 1.25f)
                            {
                                RunNearMisses++;
                                RefreshCombo(true);
                                int nmPts = 150 * Combo;
                                Score += nmPts;
                                DashCharge = Math.Min(1.0f, DashCharge + 0.22f);
                                SlowMoTimer = 0.16f;
                                ShakeTrauma = Math.Min(1.0f, ShakeTrauma + 0.18f);
                                SynthAudio.PlayNearMiss();
                                AddPopup("CLOSE CALL +" + nmPts, SmoothLane, PlayerY - 0.08f, Theme.Gold);
                            }
                        }
                    }
                }

                if (ent.Y > 1.12f || (ent.CollectedOrCleared && ent.Kind != EntityKind.Barrier))
                {
                    Entities.RemoveAt(i);
                }
            }
        }

        private void RefreshCombo(bool increment)
        {
            if (increment)
            {
                Combo = Math.Min(10, Combo + 1);
                if (Combo > BestComboThisRun) BestComboThisRun = Combo;
            }
            ComboTimer = 4.2f;
        }

        private void SpawnWave()
        {
            waveStep++;
            bool[] blocked = new bool[LaneCount];
            int pattern = rng.Next(0, 5);

            if (pattern == 0)
            {
                // Two random barriers leaving at least 3 open
                int a = rng.Next(0, LaneCount);
                int b = rng.Next(0, LaneCount);
                blocked[a] = true;
                blocked[b] = true;
            }
            else if (pattern == 1)
            {
                // Twin wall with guaranteed gap at slalomLane
                slalomLane += slalomDir;
                if (slalomLane >= LaneCount - 1) { slalomLane = LaneCount - 1; slalomDir = -1; }
                else if (slalomLane <= 0) { slalomLane = 0; slalomDir = 1; }

                for (int i = 0; i < LaneCount; i++)
                {
                    if (i != slalomLane && rng.NextDouble() < 0.72) blocked[i] = true;
                }
            }
            else if (pattern == 2)
            {
                // Center blockade or edge squeeze
                if (rng.Next(2) == 0) { blocked[1] = true; blocked[2] = true; blocked[3] = true; }
                else { blocked[0] = true; blocked[4] = true; blocked[2] = true; }
            }
            else if (pattern == 3)
            {
                // 3-barrier gate in sector 2+
                int open1 = rng.Next(0, LaneCount);
                int open2 = (open1 + 1 + rng.Next(2)) % LaneCount;
                for (int i = 0; i < LaneCount; i++)
                {
                    if (i != open1 && i != open2) blocked[i] = true;
                }
            }
            else
            {
                // Single laser pillar + high chance of orb
                blocked[rng.Next(0, LaneCount)] = true;
            }

            List<int> openLanes = new List<int>();
            for (int i = 0; i < LaneCount; i++)
            {
                if (blocked[i])
                {
                    Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = i, Y = 0.02f });
                }
                else
                {
                    openLanes.Add(i);
                }
            }

            if (openLanes.Count > 0)
            {
                int bonusLane = openLanes[rng.Next(openLanes.Count)];
                if (waveStep % 11 == 0 && !HasShield)
                {
                    Entities.Add(new TrackEntity { Kind = EntityKind.Shield, Lane = bonusLane, Y = 0.02f });
                }
                else if (rng.NextDouble() < 0.65)
                {
                    Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = bonusLane, Y = 0.02f });
                }
            }
        }

        public void EndRun(bool crashed)
        {
            Phase = GamePhase.GameOver;
            if (crashed)
            {
                ShakeTrauma = 1.0f;
                SynthAudio.PlayCrash();
                SpawnBurst(SmoothLane, PlayerY, Theme.Secondary, 34, 1.1f);
            }
            else
            {
                SynthAudio.PlayShield();
                SpawnBurst(SmoothLane, PlayerY, Theme.Primary, 28, 0.9f);
            }

            bool wasSolar = Stats.IsThemeUnlocked("solar");
            bool wasVenom = Stats.IsThemeUnlocked("venom");
            bool wasUltra = Stats.IsThemeUnlocked("ultra");

            Stats.TotalRuns++;
            Stats.TotalNearMisses += RunNearMisses;
            Stats.TotalOrbs += RunOrbs;
            if (BestComboThisRun > Stats.MaxComboEver) Stats.MaxComboEver = BestComboThisRun;
            if (ElapsedSec > Stats.LongestRunSec) Stats.LongestRunSec = ElapsedSec;

            if (Mode == GameMode.Endless && Score > Stats.BestEndless) { Stats.BestEndless = Score; NewBestAchieved = true; }
            if (Mode == GameMode.DailySeed)
            {
                Stats.BestDailyDate = DateTime.Now.ToString("yyyyMMdd");
                if (Score > Stats.BestDaily) { Stats.BestDaily = Score; NewBestAchieved = true; }
            }
            if (Mode == GameMode.Blitz60 && Score > Stats.BestBlitz) { Stats.BestBlitz = Score; NewBestAchieved = true; }

            if (!wasSolar && Stats.IsThemeUnlocked("solar")) NewlyUnlockedThemeName = "Solar Flare";
            else if (!wasVenom && Stats.IsThemeUnlocked("venom")) NewlyUnlockedThemeName = "Toxic Venom";
            else if (!wasUltra && Stats.IsThemeUnlocked("ultra")) NewlyUnlockedThemeName = "Ultraviolet";

            StatsStore.Save(Stats, customStatsPath);
        }

        public int GetCurrentModeBest()
        {
            if (Mode == GameMode.DailySeed) return Stats.BestDaily;
            if (Mode == GameMode.Blitz60) return Stats.BestBlitz;
            return Stats.BestEndless;
        }

        private void SpawnBurst(float normLane, float normY, Color tint, int count, float power)
        {
            for (int i = 0; i < count; i++)
            {
                double ang = rng.NextDouble() * Math.PI * 2.0;
                double spd = (0.15 + rng.NextDouble() * 0.85) * power;
                Particles.Add(new Particle
                {
                    X = normLane,
                    Y = normY,
                    Vx = (float)(Math.Cos(ang) * spd * 1.4),
                    Vy = (float)(Math.Sin(ang) * spd * 0.4),
                    Life = 0.35f + (float)rng.NextDouble() * 0.35f,
                    MaxLife = 0.7f,
                    Size = 2.5f + (float)rng.NextDouble() * 4.5f,
                    Tint = tint
                });
            }
        }

        private void AddPopup(string text, float lane, float y, Color tint)
        {
            Popups.Add(new FloatingPopup
            {
                Text = text,
                NormX = lane,
                NormY = y,
                Life = 0.85f,
                MaxLife = 0.85f,
                Tint = tint
            });
        }

        private void UpdateParticlesAndPopups(float dt)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Life -= dt;
                if (p.Life <= 0f) Particles.RemoveAt(i);
            }
            for (int i = Popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup f = Popups[i];
                f.NormY -= dt * 0.08f;
                f.Life -= dt;
                if (f.Life <= 0f) Popups.RemoveAt(i);
            }
        }

        public void LoadShowcaseSnapshot(int stage)
        {
            // Populates live engine states cleanly for Microsoft Store showcase screenshots
            if (stage == 0)
            {
                Phase = GamePhase.Title;
                Mode = GameMode.Endless;
                Stats.BestEndless = 4820;
                Stats.MaxComboEver = 9;
                SeedTitleDemo();
            }
            else if (stage == 1)
            {
                StartRun(GameMode.Endless);
                Score = 2480;
                Combo = 5;
                BestComboThisRun = 5;
                ComboTimer = 3.1f;
                ElapsedSec = 27.4;
                Speed = 0.94f;
                DashCharge = 1.0f;
                InvulnTimer = 0f;
                HasShield = true;
                TargetLane = 2;
                SmoothLane = 2.05f;
                RunNearMisses = 6;
                RunOrbs = 11;
                TrailLanes.AddRange(new float[] { 2.0f, 1.85f, 1.6f, 1.3f, 1.1f, 1.0f });
                Entities.Clear();
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 0, Y = 0.24f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 2, Y = 0.24f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = 3, Y = 0.36f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 1, Y = 0.56f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 4, Y = 0.56f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = 2, Y = 0.66f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 1, Y = 0.84f, NearMissChecked = true });
                AddPopup("CLOSE CALL +750", 2.0f, 0.72f, Theme.Gold);
                SpawnBurst(2.0f, 0.78f, Theme.Primary, 14, 0.5f);
            }
            else if (stage == 2)
            {
                SelectTheme("cyber");
                StartRun(GameMode.Blitz60);
                TimeRemainingSec = 18.4;
                ElapsedSec = 41.6;
                Score = 6340;
                Combo = 8;
                BestComboThisRun = 8;
                ComboTimer = 3.8f;
                DashCharge = 0.0f;
                DashActiveTimer = 0.26f;
                TargetLane = 3;
                SmoothLane = 3.0f;
                RunNearMisses = 12;
                RunOrbs = 19;
                RunShreds = 4;
                Entities.Clear();
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 0, Y = 0.30f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 1, Y = 0.30f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 2, Y = 0.30f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Shield, Lane = 4, Y = 0.44f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Barrier, Lane = 2, Y = 0.62f });
                Entities.Add(new TrackEntity { Kind = EntityKind.Orb, Lane = 3, Y = 0.55f });
                AddPopup("SHRED +2000", 3.0f, 0.68f, Theme.Gold);
                SpawnBurst(3.0f, PlayerY, Theme.Secondary, 24, 0.8f);
            }
            else
            {
                StartRun(GameMode.Endless);
                Score = 5190;
                Combo = 1;
                BestComboThisRun = 9;
                ElapsedSec = 64.2;
                RunNearMisses = 14;
                RunOrbs = 22;
                RunShreds = 5;
                Stats.BestEndless = 5190;
                NewBestAchieved = true;
                NewlyUnlockedThemeName = "Ultraviolet";
                Phase = GamePhase.GameOver;
            }
        }
    }
}
