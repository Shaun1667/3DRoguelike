using System;
using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Human 총 단계(3-10): 단계 판정(권총 → 돌격소총 → 레이저포, 권총 없으면 대기), E 스킬 해금, HUD 글자, 알림 조사,
    /// 미사일 폭발 피해 · 재사용 대기, 표 검사, 판 저장으로 다시 계산 · 판 끝 초기화, 표 값(BALANCE 19번).
    /// </summary>
    public class HumanWeaponTests
    {
        static readonly RunSeed Seed = new RunSeed(0xBEEF01u);

        static WeaponSpec Spec(HumanWeapon weapon, string name, int human, int damage, FireMode mode, float interval, int magazine) => new WeaponSpec
        {
            weapon = weapon, displayName = name, humanRequired = human, damage = damage, mode = mode, fireInterval = interval,
            magazine = magazine, reloadTime = 1f, range = 40f, pierce = mode == FireMode.Beam ? 4 : 1, aimMoveMultiplier = 0.5f,
        };

        static MissileSpec Missile(int human = 12) => new MissileSpec
        {
            displayName = "미사일 포", humanRequired = human, damage = 80, radius = 4.5f, edgeDamageRatio = 0.4f, cooldown = 10f, speed = 28f, range = 45f,
        };

        static HumanWeaponLadder Ladder() => new HumanWeaponLadder(new[]
        {
            Spec(HumanWeapon.Pistol, "권총", 0, 6, FireMode.Single, 0.22f, 12),
            Spec(HumanWeapon.Rifle, "돌격소총", 4, 5, FireMode.Auto, 0.1f, 30),
            Spec(HumanWeapon.Laser, "레이저포", 8, 5, FireMode.Beam, 0.08f, 40),
        }, Missile());

        static List<RewardDefinition> Rewards() => new List<RewardDefinition>
        {
            new RewardDefinition("human_pistol", "권총 손질", "", Tendency.Human, 1, RewardRarity.Common, new[] { new StatEffect(UpgradeStat.PistolDamage, 20f) }),
            new RewardDefinition("human_rare", "희귀", "", Tendency.Human, 2, RewardRarity.Rare, new[] { new StatEffect(UpgradeStat.PistolMagazine, 40f) }),
            new RewardDefinition("weapon_pistol", "권총", "", Tendency.Human, 0, RewardRarity.Common, unlock: RewardUnlock.Pistol, guaranteeFromDungeon: 0),
        };

        [Test]
        public void Stage_FollowsHuman_AtOrAboveEachValue()
        {
            HumanWeaponLadder ladder = Ladder();
            var expect = new Dictionary<int, int> { { 0, 0 }, { 3, 0 }, { 4, 1 }, { 7, 1 }, { 8, 2 }, { 11, 2 }, { 12, 2 }, { 99, 2 } };
            foreach (KeyValuePair<int, int> pair in expect)
                Assert.That(ladder.StageFor(pair.Key, hasPistol: true), Is.EqualTo(pair.Value), $"Human {pair.Key}");
            Assert.That(ladder[ladder.StageFor(4, true)].weapon, Is.EqualTo(HumanWeapon.Rifle));
            Assert.That(ladder.IndexOf(HumanWeapon.Laser), Is.EqualTo(2));
            Assert.That(ladder.IndexOf(HumanWeapon.None), Is.EqualTo(-1));
        }

        [Test]
        public void WithoutPistol_WaitsEvenWithHighHuman_ThenJumpsWhenPistolArrives()
        {
            HumanWeaponLadder ladder = Ladder();
            Assert.That(ladder.StageFor(20, hasPistol: false), Is.EqualTo(-1), "맨몸: Human이 넘어도 대기");
            Assert.That(ladder.MissileUnlocked(20, hasPistol: false), Is.False);
            Assert.That(ladder.TryNext(20, false, out string next, out int left, out bool waiting), Is.True);
            Assert.That((next, left, waiting), Is.EqualTo(("권총", 0, true)));
            Assert.That(ladder.StageFor(9, hasPistol: true), Is.EqualTo(2), "권총을 얻는 순간 Human에 맞는 단계");
        }

        [Test]
        public void Missile_NeedsLastStageAndItsOwnValue()
        {
            HumanWeaponLadder ladder = Ladder();
            Assert.That(ladder.MissileUnlocked(11, true), Is.False);
            Assert.That(ladder.MissileUnlocked(12, true), Is.True);
            Assert.That(ladder.TryNext(9, true, out string next, out int left, out _), Is.True);
            Assert.That((next, left), Is.EqualTo(("미사일 포", 3)));
            Assert.That(ladder.TryNext(12, true, out _, out _, out _), Is.False, "다 열림");
        }

        [Test]
        public void Describe_ShowsWeaponAndHumanToNext()
        {
            HumanWeaponLadder ladder = Ladder();
            Assert.That(ladder.Describe(0, 0, true, false), Is.EqualTo("권총 · 돌격소총까지 Human 4"));
            Assert.That(ladder.Describe(1, 5, true, false), Is.EqualTo("돌격소총 · 레이저포까지 Human 3"));
            Assert.That(ladder.Describe(2, 10, true, false), Is.EqualTo("레이저포 · 미사일 포까지 Human 2"));
            Assert.That(ladder.Describe(2, 12, true, true), Is.EqualTo("레이저포 · E 미사일 포"));
            Assert.That(ladder.Describe(-1, 9, false, false), Does.StartWith("맨몸"));
        }

        [Test]
        public void EvolvedMessage_UsesTheRightParticle()
        {
            Assert.That(HumanWeaponLadder.EvolvedMessage("돌격소총"), Is.EqualTo("돌격소총으로 진화"));
            Assert.That(HumanWeaponLadder.EvolvedMessage("레이저포"), Is.EqualTo("레이저포로 진화"));
            Assert.That(HumanWeaponLadder.EvolvedMessage("권총"), Is.EqualTo("권총으로 진화"));
            Assert.That(HumanWeaponLadder.EvolvedMessage("레일"), Is.EqualTo("레일로 진화"), "ㄹ 받침은 '로'");
        }

        [Test]
        public void Ladder_RejectsBadTables()
        {
            WeaponSpec pistol = Spec(HumanWeapon.Pistol, "권총", 0, 6, FireMode.Single, 0.22f, 12);
            WeaponSpec rifle = Spec(HumanWeapon.Rifle, "돌격소총", 4, 5, FireMode.Auto, 0.1f, 30);
            Assert.That(() => new HumanWeaponLadder(new WeaponSpec[0], Missile()), Throws.ArgumentException);
            Assert.That(() => new HumanWeaponLadder(new[] { rifle }, Missile()), Throws.ArgumentException, "첫 줄은 권총");
            WeaponSpec pistolAt2 = pistol; pistolAt2.humanRequired = 2;
            Assert.That(() => new HumanWeaponLadder(new[] { pistolAt2, rifle }, Missile()), Throws.ArgumentException, "권총은 Human 0");
            WeaponSpec rifleAt0 = rifle; rifleAt0.humanRequired = 0;
            Assert.That(() => new HumanWeaponLadder(new[] { pistol, rifleAt0 }, Missile()), Throws.ArgumentException, "단계마다 더 많이");
            Assert.That(() => new HumanWeaponLadder(new[] { pistol, rifle, rifle }, Missile()), Throws.ArgumentException);
            Assert.That(() => new HumanWeaponLadder(new[] { pistol, rifle }, Missile(human: 3)), Throws.ArgumentException, "미사일은 마지막 단계 이상");
            WeaponSpec broken = rifle; broken.aimMoveMultiplier = 1.5f;
            Assert.That(() => new HumanWeaponLadder(new[] { pistol, broken }, Missile()), Throws.InstanceOf<ArgumentOutOfRangeException>());
            MissileSpec noRadius = Missile(); noRadius.radius = 0f;
            Assert.That(() => new HumanWeaponLadder(new[] { pistol, rifle }, noRadius), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Missile_DamageFallsOffToEdge_AndScalesWithGunDamage()
        {
            MissileSpec missile = Missile();
            Assert.That(missile.DamageAt(0f), Is.EqualTo(80));
            Assert.That(missile.DamageAt(2.25f), Is.EqualTo(56), "반경 절반 = 80 × 0.7");
            Assert.That(missile.DamageAt(4.5f), Is.EqualTo(32), "가장자리 = 80 × 0.4");
            Assert.That(missile.DamageAt(4.6f), Is.EqualTo(0), "반경 밖");
            Assert.That(missile.DamageAt(-1f), Is.EqualTo(80));
            Assert.That(missile.DamageAt(0f, 1.2f), Is.EqualTo(96), "총 피해 +20%");
        }

        [Test]
        public void SkillCooldown_UseWaitReset()
        {
            var cooldown = new SkillCooldown();
            Assert.That(cooldown.IsReady(0), Is.True);
            Assert.That(cooldown.TryUse(5, 10f), Is.True);
            Assert.That(cooldown.TryUse(6, 10f), Is.False, "대기 중");
            Assert.That(cooldown.Remaining(7.5), Is.EqualTo(7.5f).Within(1e-4f));
            Assert.That(cooldown.IsReady(15), Is.True);
            Assert.That(cooldown.TryUse(15, 10f), Is.True);
            cooldown.Reset();
            Assert.That(cooldown.IsReady(16), Is.True);
            Assert.That(cooldown.Remaining(16), Is.EqualTo(0f));
            Assert.That(() => cooldown.TryUse(0, -1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void GunUpgrades_CarryOverToEveryStage()
        {
            HumanWeaponLadder ladder = Ladder();
            var sheet = new UpgradeSheet();
            sheet.Add(Rewards()[0]); // 총 피해 +20%
            sheet.Add(Rewards()[1]); // 탄창 +40%
            Assert.That(sheet.ScaleInt(UpgradeStat.PistolDamage, ladder[0].damage), Is.EqualTo(7));
            Assert.That(sheet.ScaleInt(UpgradeStat.PistolDamage, ladder[1].damage), Is.EqualTo(6));
            Assert.That(sheet.ScaleInt(UpgradeStat.PistolMagazine, ladder[1].magazine), Is.EqualTo(42));
            Assert.That(sheet.ScaleInt(UpgradeStat.PistolMagazine, ladder[2].magazine), Is.EqualTo(56));
            Assert.That(UpgradeStats.Label(UpgradeStat.PistolDamage), Is.EqualTo("총 피해"));
        }

        [Test]
        public void RewardsAndEvolutions_RaiseHuman_ThatPicksTheStage()
        {
            HumanWeaponLadder ladder = Ladder();
            var stats = new RunStats(Seed, 0);
            for (int i = 0; i < 4; i++) stats.TakeReward(Rewards()[0]);
            Assert.That(ladder.StageFor(stats.Human, stats.Upgrades.Has(RewardUnlock.Pistol)), Is.EqualTo(-1), "Human 4 · 권총 없음 = 대기");
            stats.TakeReward(Rewards()[2]);
            Assert.That(ladder.StageFor(stats.Human, stats.Upgrades.Has(RewardUnlock.Pistol)), Is.EqualTo(1), "권총을 얻자 바로 돌격소총");
            var tree = new EvolutionTree(new[] { new EvolutionNode("h", "H", "", Tendency.Human, 2, new[] { new StatEffect(UpgradeStat.PistolDamage, 10f) }) });
            stats.GainExperience(10, new LevelCurve(new[] { 10 }, 0, 5));
            Assert.That(stats.TakeEvolution(tree.Nodes[0], tree), Is.True);
            stats.TakeReward(Rewards()[1]);
            Assert.That(stats.Human, Is.EqualTo(8));
            Assert.That(ladder.StageFor(stats.Human, true), Is.EqualTo(2), "보상 +1 × 4 · 진화 +2 · 희귀 +2 = 레이저포");
        }

        [Test]
        public void RunSave_RecomputesStage_WithoutNewFormat_AndDebugHumanIsNotSaved()
        {
            HumanWeaponLadder ladder = Ladder();
            var session = new RunSession(Seed, 2);
            session.Stats.TakeReward(Rewards()[2]);
            for (int i = 0; i < 4; i++) session.Stats.TakeReward(Rewards()[1]); // Human 8
            session.Stats.TakeReward(Rewards()[0]); // 9
            session.Stats.DebugAddHuman(5); // 14 — 디버그는 저장에 안 남음
            Assert.That(ladder.MissileUnlocked(session.Stats.Human, true), Is.True);
            RunSaveData data = RunSaveRules.Capture(session, 3f);
            Assert.That(data.human, Is.EqualTo(9), "디버그 +5는 빼고 담음");
            Assert.That(data.version, Is.EqualTo(3), "형식 그대로 — 단계는 성향 · 권총에서 다시 계산");
            RunSaveData read = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(data));
            Assert.That(RunSaveRules.TryRestore(read, Rewards(), 2, false, out RunSession back, out _, out string error), Is.True, error);
            Assert.That(back.Stats.Human, Is.EqualTo(9));
            Assert.That(ladder.StageFor(back.Stats.Human, back.Stats.Upgrades.Has(RewardUnlock.Pistol)), Is.EqualTo(2), "이어 하기 = 레이저포");
            Assert.That(ladder.MissileUnlocked(back.Stats.Human, true), Is.False, "디버그로 올린 Human은 빠짐");

            Assert.That(session.Stats.Die("테스트", 1f), Is.True);
            session.Stats.DebugAddHuman(3);
            Assert.That(session.Stats.Human, Is.EqualTo(14), "판이 끝나면 디버그도 안 쌓임");
            var next = new RunSession(Seed, 2);
            Assert.That(ladder.StageFor(next.Stats.Human, next.Stats.Upgrades.Has(RewardUnlock.Pistol)), Is.EqualTo(-1), "새 판 = 맨몸 · Human 0");
        }

        [Test]
        public void Specs_GetStrongerEachStage()
        {
            HumanWeaponLadder ladder = LoadAsset().ToLadder();
            for (int i = 1; i < ladder.Count; i++)
            {
                Assert.That(ladder[i].BurstDps, Is.GreaterThan(ladder[i - 1].BurstDps), ladder[i].displayName);
                Assert.That(ladder[i].SustainedDps, Is.GreaterThan(ladder[i - 1].SustainedDps), ladder[i].displayName);
            }
        }

        static HumanWeaponTable LoadAsset()
        {
            var table = AssetDatabase.LoadAssetAtPath<HumanWeaponTable>("Assets/Game/Data/HumanWeapons.asset");
            Assert.That(table, Is.Not.Null, "Tools/Game/Setup Weapons");
            return table;
        }

        [Test]
        public void HumanWeaponsAsset_MatchesBalance()
        {
            HumanWeaponTable table = LoadAsset();
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/Game/Data/PlayerTuning.asset");
            Assert.That(tuning.humanWeapons, Is.SameAs(table), "PlayerTuning.humanWeapons");
            Assert.That(table.weapons.Length, Is.EqualTo(3));

            WeaponSpec pistol = table.weapons[0].spec;
            Assert.That((pistol.weapon, pistol.displayName, pistol.humanRequired, pistol.mode), Is.EqualTo((HumanWeapon.Pistol, "권총", 0, FireMode.Single)));
            Assert.That((pistol.damage, pistol.magazine, pistol.fireInterval, pistol.reloadTime, pistol.range, pistol.aimMoveMultiplier),
                        Is.EqualTo((tuning.pistolDamage, tuning.pistolMagazine, tuning.pistolFireInterval, tuning.pistolReloadTime, tuning.pistolRange, tuning.aimMoveMultiplier)),
                        "권총 줄 = PlayerTuning 권총 값(BALANCE 3번)");
            Assert.That((pistol.spreadDegrees, pistol.pierce), Is.EqualTo((0f, 1)));

            WeaponSpec rifle = table.weapons[1].spec;
            Assert.That((rifle.weapon, rifle.displayName, rifle.humanRequired, rifle.mode), Is.EqualTo((HumanWeapon.Rifle, "돌격소총", 4, FireMode.Auto)));
            Assert.That((rifle.damage, rifle.fireInterval, rifle.magazine, rifle.reloadTime, rifle.range, rifle.spreadDegrees, rifle.pierce, rifle.aimMoveMultiplier),
                        Is.EqualTo((5, 0.1f, 30, 1.8f, 50f, 1.5f, 1, 0.5f)));

            WeaponSpec laser = table.weapons[2].spec;
            Assert.That((laser.weapon, laser.displayName, laser.humanRequired, laser.mode), Is.EqualTo((HumanWeapon.Laser, "레이저포", 8, FireMode.Beam)));
            Assert.That((laser.damage, laser.fireInterval, laser.magazine, laser.reloadTime, laser.range, laser.spreadDegrees, laser.pierce, laser.aimMoveMultiplier),
                        Is.EqualTo((5, 0.08f, 40, 2f, 60f, 0f, 4, 0.45f)));

            MissileSpec missile = table.missile;
            Assert.That((missile.displayName, missile.humanRequired, missile.damage, missile.radius, missile.edgeDamageRatio, missile.cooldown, missile.speed, missile.range),
                        Is.EqualTo(("미사일 포", 12, 80, 4.5f, 0.4f, 10f, 28f, 45f)));

            Assert.That(table.weapons[0].model, Is.Null, "권총은 플레이어 프리팹의 도형");
            Assert.That(table.weapons[1].model, Is.Not.Null);
            Assert.That(table.weapons[2].model, Is.Not.Null);
            Assert.That(table.missileModel, Is.Not.Null);
            Assert.That(() => table.ToLadder(), Throws.Nothing);
        }
    }
}
