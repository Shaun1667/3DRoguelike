using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>판이 어떻게 끝났나. 끝에만 추가한다.</summary>
    public enum RunOutcome
    {
        /// <summary>아직 진행 중.</summary>
        Playing,
        Died,
        /// <summary>보스 방을 깼다. 던전 하나만 시험하는 층 씬(Floor를 바로 Play)에서만 쓴다.</summary>
        FloorCleared,
        /// <summary>월드 길의 마지막 던전을 깨서 지역을 끝냈다.</summary>
        RegionCleared,
    }

    /// <summary>결과 화면에 보여 줄 판 기록. 시간은 화면 쪽이 재서 넘긴다(규칙은 시계를 모른다).</summary>
    public sealed class RunStats
    {
        public RunStats(RunSeed seed, int battleRooms)
        {
            if (battleRooms < 0) throw new ArgumentOutOfRangeException(nameof(battleRooms));
            Seed = seed;
            BattleRooms = battleRooms;
        }

        public RunSeed Seed { get; }
        /// <summary>깰 방 수(적이 나오는 방: 전투 · 보스). 월드에서는 들어간 던전마다 더한다.</summary>
        public int BattleRooms { get; private set; }
        /// <summary>월드 길의 던전 수. 층 씬만 시험할 때는 0.</summary>
        public int Dungeons { get; private set; }
        public int DungeonsCleared { get; private set; }
        public int RoomsCleared { get; private set; }
        public int Kills { get; private set; }
        public RunOutcome Outcome { get; private set; }
        /// <summary>죽게 한 공격. 죽지 않았으면 null.</summary>
        public string DeathCause { get; private set; }
        public float ElapsedSeconds { get; private set; }
        /// <summary>판 안 성향(핵심 설계 규칙 4: 고른 보상으로만 오르고 판마다 0에서 시작).</summary>
        public int Beast { get; private set; }
        public int Human { get; private set; }
        public IReadOnlyList<RewardDefinition> RewardsTaken => rewardsTaken;
        /// <summary>고른 보상의 능력치 강화 합계(판마다 0에서 시작).</summary>
        public UpgradeSheet Upgrades { get; } = new UpgradeSheet();

        readonly List<RewardDefinition> rewardsTaken = new List<RewardDefinition>();

        /// <summary>보상을 골랐다. 그 성향이 보상의 양만큼 오르고, 효과가 강화 합계에 더해진다.</summary>
        /// <returns>판이 진행 중이라 반영했으면 true</returns>
        public bool TakeReward(RewardDefinition reward)
        {
            if (reward == null) throw new ArgumentNullException(nameof(reward));
            if (Outcome != RunOutcome.Playing) return false;
            if (reward.Tendency == Tendency.Beast) Beast += reward.Amount; else Human += reward.Amount;
            rewardsTaken.Add(reward);
            Upgrades.Add(reward);
            return true;
        }

        /// <summary>판 안 경험치 · 레벨 · 고른 진화(판마다 새로 — 로그라이크).</summary>
        public RunLevel Level { get; } = new RunLevel();

        /// <summary>
        /// 적을 쓰러뜨려 경험치를 얻는다(판이 진행 중일 때만). 곡선대로 레벨이 오르면 진화를 고를 몫이 생긴다.
        /// </summary>
        /// <returns>이번에 오른 레벨 수</returns>
        public int GainExperience(int amount, LevelCurve curve)
        {
            if (Outcome != RunOutcome.Playing || amount <= 0) return 0;
            return Level.Add(amount, curve);
        }

        /// <summary>
        /// 레벨업 몫으로 진화 하나를 고른다: 갈래 성향이 노드의 양만큼 오르고, 효과가 강화 합계에 더해진다(보상과 같은 합계).
        /// 몫이 없거나 아직 열리지 않은 노드면 false.
        /// </summary>
        public bool TakeEvolution(EvolutionNode node, EvolutionTree tree)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));
            if (Outcome != RunOutcome.Playing || !Level.Take(node, tree, Upgrades)) return false;
            ApplyEvolution(node);
            return true;
        }

        /// <summary>성향 · 효과만 더한다(고르기 · 되살리기 같이).</summary>
        internal void ApplyEvolution(EvolutionNode node)
        {
            if (node.Branch == Tendency.Beast) Beast += node.Amount; else Human += node.Amount;
            Upgrades.AddEffects(node.Effects);
        }

        /// <summary>
        /// 디버그 창 전용: Human을 바로 올린다(총 단계 확인). 고른 보상 · 진화가 아니라 저장에 담기지 않는다 — 이어 하면 고른 것만큼으로 돌아간다(핵심 설계 규칙 4).
        /// </summary>
        public void DebugAddHuman(int amount)
        {
            if (Outcome != RunOutcome.Playing) return;
            int added = Math.Max(-Human, amount);
            Human += added;
            DebugHuman += added;
        }

        /// <summary>디버그 창으로 더한 Human(저장할 때 뺀다 — 저장의 성향은 고른 보상 · 진화와 맞아야 한다).</summary>
        public int DebugHuman { get; private set; }

        /// <summary>
        /// 디버그 창 전용: Beast를 바로 올린다(평타 단계 확인, 3-11). <see cref="DebugAddHuman"/>과 같이 저장에 담기지 않는다.
        /// </summary>
        public void DebugAddBeast(int amount)
        {
            if (Outcome != RunOutcome.Playing) return;
            int added = Math.Max(-Beast, amount);
            Beast += added;
            DebugBeast += added;
        }

        /// <summary>디버그 창으로 더한 Beast(저장할 때 뺀다).</summary>
        public int DebugBeast { get; private set; }

        /// <summary>월드 판으로 쓴다(판 처음에 한 번).</summary>
        public void UseWorld(int dungeons)
        {
            if (dungeons < 0) throw new ArgumentOutOfRangeException(nameof(dungeons));
            Dungeons = dungeons;
        }

        /// <summary>던전에 들어가 그 층의 깰 방 수를 더한다.</summary>
        public void AddBattleRooms(int rooms)
        {
            if (rooms < 0) throw new ArgumentOutOfRangeException(nameof(rooms));
            BattleRooms += rooms;
        }

        public void RecordDungeonCleared()
        {
            if (Outcome == RunOutcome.Playing && DungeonsCleared < Dungeons) DungeonsCleared++;
        }

        public void RecordKill()
        {
            if (Outcome == RunOutcome.Playing) Kills++;
        }

        public void RecordRoomCleared()
        {
            if (Outcome == RunOutcome.Playing) RoomsCleared++;
        }

        /// <summary>저장 파일에서 되살릴 때만(<see cref="RunSaveRules"/>). 성향 · 강화는 고른 보상을 다시 반영해 얻는다.</summary>
        internal void RestoreCounts(int battleRooms, int dungeonsCleared, int roomsCleared, int kills)
        {
            if (battleRooms < 0 || dungeonsCleared < 0 || dungeonsCleared > Dungeons || roomsCleared < 0 || kills < 0)
                throw new ArgumentOutOfRangeException(nameof(battleRooms), "Saved run counts are out of range.");
            BattleRooms = battleRooms;
            DungeonsCleared = dungeonsCleared;
            RoomsCleared = roomsCleared;
            Kills = kills;
        }


        /// <returns>이번에 판이 끝났으면 true. 이미 끝났으면 false.</returns>
        public bool Die(string cause, float elapsedSeconds)
        {
            if (Outcome != RunOutcome.Playing) return false;
            Outcome = RunOutcome.Died;
            DeathCause = string.IsNullOrEmpty(cause) ? "알 수 없음" : cause;
            ElapsedSeconds = elapsedSeconds;
            return true;
        }

        /// <returns>이번에 판이 끝났으면 true. 이미 끝났으면 false.</returns>
        public bool ClearFloor(float elapsedSeconds)
        {
            if (Outcome != RunOutcome.Playing) return false;
            Outcome = RunOutcome.FloorCleared;
            ElapsedSeconds = elapsedSeconds;
            return true;
        }

        /// <returns>이번에 판이 끝났으면 true. 이미 끝났으면 false.</returns>
        public bool ClearRegion(float elapsedSeconds)
        {
            if (Outcome != RunOutcome.Playing) return false;
            Outcome = RunOutcome.RegionCleared;
            ElapsedSeconds = elapsedSeconds;
            return true;
        }

        /// <summary>"m:ss". 한 시간이 넘으면 "h:mm:ss".</summary>
        public static string FormatTime(float seconds)
        {
            int total = Math.Max(0, (int)Math.Floor(seconds));
            int hours = total / 3600;
            int minutes = total / 60 % 60;
            int secs = total % 60;
            return hours > 0 ? $"{hours}:{minutes:00}:{secs:00}" : $"{minutes}:{secs:00}";
        }
    }
}
