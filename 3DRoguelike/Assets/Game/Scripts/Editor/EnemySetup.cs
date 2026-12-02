using Game.Rules;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Game.EditorTools
{
    /// <summary>
    /// 숲 적 4종의 수치 에셋(`Data/Enemies/*Tuning.asset`) · 프리팹(`Prefabs/Enemies/{종}_Mutant|E.prefab`) · 구성 표(`Data/EnemyRoster.asset`)를 만든다.
    /// `TestRoomSetup`이 부른다. 여러 번 실행해도 결과가 같고, 수치 에셋 · 구성 표의 값은 없을 때만 만들고 덮어쓰지 않는다(구성 표의 프리팹 칸만 채운다).
    /// 모양은 VARCO 모델(<see cref="Models"/> 표, Art/Enemies/Models)을 프리팹의 <c>Body/Model</c>로 넣는다.
    /// Mutant(네 발) = 네 발 리깅 모델(Models/Rigged/{파일}_Rigged, Blender Generic 리그) + Animator, E 개체(두 발) = 리깅 모델(Models/Rigged, Mixamo) + Animator —
    /// 동작 · 컨트롤러는 <see cref="EnemyAnimationSetup"/>. 리깅 파일이 없으면 정적 모델로 만든다(움직임은 Enemy의 몸 기울이기).
    /// 모델 파일 · 텍스처가 없으면 예전 임시 도형(Mutant = 네 발로 낮고 긴 몸, E 개체 = 세운 캡슐)으로 만든다.
    /// 충돌체 · NavMeshAgent 크기는 모델과 상관없이 <see cref="Looks"/> 표에서 정해진다.
    /// </summary>
    public static class EnemySetup
    {
        internal const string RosterPath = "Assets/Game/Data/EnemyRoster.asset";
        private const string TuningFolder = "Assets/Game/Data/Enemies";
        private const string PrefabFolder = "Assets/Game/Prefabs/Enemies";
        private const string ArtFolder = "Assets/Game/Art/Enemies";
        private const string WarningMaterialPath = "Assets/Game/Art/Warning.mat";

        /// <summary>
        /// 종마다 임시 모양 · 충돌 크기: 색, Mutant(폭 · 몸 높이 · 길이), E 개체(지름 · 키), ① 동물(폭 · 몸 높이 · 길이 — 길이 = Models 표의 동물 크기). 새 종 = 한 줄.
        /// 새 종(3-12)의 Mutant 칸 = ② 모델 크기(① × 약 1.2, 2026-11-30), E 칸 = ③ 모델(EvolvedNew, 2026-12-01) 키 · 몸 두께(Models 표의 E 크기와 같게 — ②보다 조금 크게, 정한 것 Claude · 확인 필요).
        /// </summary>
        private static readonly (EnemySpecies species, Color color, Vector3 mutant, Vector2 evolved, Vector3 animal)[] Looks =
        {
            (EnemySpecies.Badger, new Color(0.33f, 0.33f, 0.36f), new Vector3(0.6f, 0.45f, 1.2f), new Vector2(0.7f, 1.7f), new Vector3(0.5f, 0.4f, 0.95f)),
            (EnemySpecies.Boar, new Color(0.42f, 0.28f, 0.18f), new Vector3(1.0f, 0.8f, 1.9f), new Vector2(1.1f, 2.1f), new Vector3(0.75f, 0.7f, 1.6f)),
            (EnemySpecies.Hare, new Color(0.72f, 0.62f, 0.48f), new Vector3(0.35f, 0.35f, 0.7f), new Vector2(0.45f, 1.1f), new Vector3(0.35f, 0.35f, 0.7f)),
            (EnemySpecies.Toad, new Color(0.32f, 0.48f, 0.22f), new Vector3(1.0f, 0.45f, 0.9f), new Vector2(0.9f, 1.4f), new Vector3(0.45f, 0.3f, 0.6f)),
            (EnemySpecies.RaccoonDog, new Color(0.40f, 0.34f, 0.28f), new Vector3(0.55f, 0.45f, 1.0f), new Vector2(0.6f, 1.3f), new Vector3(0.4f, 0.42f, 0.8f)),
            (EnemySpecies.Fox, new Color(0.78f, 0.42f, 0.18f), new Vector3(0.45f, 0.5f, 1.3f), new Vector2(0.7f, 1.7f), new Vector3(0.45f, 0.5f, 1.1f)),
            (EnemySpecies.Wolf, new Color(0.45f, 0.45f, 0.47f), new Vector3(0.66f, 0.72f, 1.8f), new Vector2(0.8f, 2.0f), new Vector3(0.55f, 0.6f, 1.5f)),
            (EnemySpecies.LeopardCat, new Color(0.62f, 0.52f, 0.36f), new Vector3(0.38f, 0.45f, 1.0f), new Vector2(0.55f, 1.25f), new Vector3(0.32f, 0.38f, 0.85f)),
            (EnemySpecies.Marten, new Color(0.52f, 0.36f, 0.2f), new Vector3(0.34f, 0.31f, 0.9f), new Vector2(0.5f, 1.1f), new Vector3(0.28f, 0.26f, 0.75f)),
            (EnemySpecies.Goral, new Color(0.55f, 0.52f, 0.46f), new Vector3(0.6f, 0.84f, 1.7f), new Vector2(0.8f, 2.0f), new Vector3(0.5f, 0.7f, 1.4f)),
            (EnemySpecies.Tiger, new Color(0.85f, 0.5f, 0.15f), new Vector3(1.08f, 1.02f, 2.9f), new Vector2(1.1f, 2.75f), new Vector3(0.9f, 0.85f, 2.4f)),
            (EnemySpecies.Bear, new Color(0.12f, 0.11f, 0.11f), new Vector3(1.02f, 0.9f, 1.8f), new Vector2(1.1f, 2.2f), new Vector3(0.85f, 0.75f, 1.5f)),
            (EnemySpecies.Otter, new Color(0.38f, 0.28f, 0.2f), new Vector3(0.54f, 0.4f, 1.15f), new Vector2(0.6f, 1.3f), new Vector3(0.45f, 0.33f, 0.95f)),
        };

        /// <summary>
        /// 새 종(3-12)의 같은 행동 기존 종. ③ E 개체는 2026-12-01부터 제 모델(EvolvedNew) — 행동 · 수치 에셋 · 동작 표는 이 기존 종 ③의 것을 그대로 쓴다(대역이던 프리팹과 같은 공격).
        /// 리그가 든 ③ 모델 파일이 없으면 ③ 칸을 이 기존 종 프리팹으로 대신한다. ② Mutant는 2026-11-30부터 진짜 모델(MutantNew), 없으면 같은 방식으로 대신.
        /// </summary>
        internal static readonly (EnemySpecies species, EnemySpecies standIn)[] StandIns =
        {
            (EnemySpecies.Wolf, EnemySpecies.Badger),
            (EnemySpecies.LeopardCat, EnemySpecies.Hare),
            (EnemySpecies.Marten, EnemySpecies.Hare),
            (EnemySpecies.Goral, EnemySpecies.Boar),
            (EnemySpecies.Tiger, EnemySpecies.Boar),
            (EnemySpecies.Bear, EnemySpecies.Boar),
            (EnemySpecies.Otter, EnemySpecies.Toad),
        };

        /// <summary>E 개체 색을 이 색 쪽으로 조금 당겨 Mutant와 구별한다.</summary>
        private static readonly Color EvolvedTint = new Color(0.65f, 0.2f, 0.2f);

        private const string ModelFolder = ArtFolder + "/Models";
        private const string ModelMaterialFolder = ModelFolder + "/Materials";
        private const int ModelAlbedoSize = 1024;
        private const int ModelDetailSize = 1024; // 노멀 · 금속/매끄러움
        private const float ModelMetallicScale = 0.2f; // 털 · 가죽이라 금속감은 거의 뺀다
        private const float ModelSmoothnessScale = 0.5f;

        /// <summary>
        /// VARCO 모델 표: 종 · 모습 → 파일 이름(텍스처 Art/Enemies/Models/{file}_tex/{file}_0|1|2_Image_*.png · 재질 Materials/{file}.mat · 정적 모델 {file}.fbx), 목표 크기, 정면 보정(Y 회전, 도), 위치 보정,
        /// 리깅 모델 자리(rigged, null이면 Models/Rigged/{file}.fbx(E) · {file}_Rigged.fbx(Mutant)) — 리깅 모델을 바꿀 때(예: 로우폴리) 이 칸 하나만 바꾼다,
        /// 네 발 발 빠르기(feet: 걷기 x · 달리기 y, m/s, 모델 길이 1 기준, 0이면 클립에서 잰다).
        /// 목표 크기: Mutant = 앞뒤(z) 길이(충돌 캡슐 길이와 같게), E 개체 = 키(충돌 캡슐 높이와 같게, 토끼는 귀만큼 더).
        /// 가져온 모델은 모두 +z가 앞이라 회전 보정은 0. 위치는 바닥 가운데를 발밑 피벗에 자동으로 맞춘 뒤 offset을 더한다.
        /// </summary>
        private static readonly (EnemySpecies species, EnemyGrade grade, string file, float size, float yaw, Vector3 offset, string rigged, Vector3 feet)[] Models =
        {
            (EnemySpecies.Badger, EnemyGrade.Mutant, "Badger_Mutant", 1.38f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Boar, EnemyGrade.Mutant, "Boar_Mutant", 2.22f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Hare, EnemyGrade.Mutant, "Hare_Mutant", 0.84f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Toad, EnemyGrade.Mutant, "Toad_Mutant", 1.08f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Badger, EnemyGrade.Evolved, "Badger_E", 1.7f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Boar, EnemyGrade.Evolved, "Boar_E", 2.1f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Hare, EnemyGrade.Evolved, "Hare_E", 1.25f, 0f, Vector3.zero, null, Vector3.zero),
            (EnemySpecies.Toad, EnemyGrade.Evolved, "Toad_E", 1.4f, 0f, Vector3.zero, null, Vector3.zero),
            // 도시(2026-11-27): 네 발 = Blender 리그(Jaw · 여우 꼬리 TailB 더함, 발 빠르기는 감독이 Blender에서 잰 값), E = VARCO 사람형 자동 리깅 원본(하이폴리, Humanoid)
            (EnemySpecies.RaccoonDog, EnemyGrade.Mutant, "RaccoonDog_Mutant", 1.0f, 0f, Vector3.zero, ModelFolder + "/RaccoonDog_Mutant.fbx", new Vector3(0.38f, 1.5f, 0f)),
            (EnemySpecies.Fox, EnemyGrade.Mutant, "Fox_Mutant", 1.3f, 0f, Vector3.zero, ModelFolder + "/Fox_Mutant.fbx", new Vector3(0.40f, 2.5f, 0f)),
            (EnemySpecies.RaccoonDog, EnemyGrade.Evolved, "RaccoonDog_E", 1.3f, 0f, Vector3.zero, ModelFolder + "/VarcoRigE/RaccoonDog_E_VarcoRig.fbx", Vector3.zero),
            (EnemySpecies.Fox, EnemyGrade.Evolved, "Fox_E", 1.7f, 0f, Vector3.zero, ModelFolder + "/VarcoRigE/Fox_E_VarcoRig.fbx", Vector3.zero),
            // 3-12 ① 동물 13종(2026-11-30): Blender 리그(Generic, 앞 -Y = Fox_Mutant와 같음) · Animal/{file}.fbx + @동작, 발 빠르기 = 감독이 Blender에서 잰 값((걷기 · 달리기 · 돌진, 원본 크기 m/s)).
            // 2026-11-30 감독이 발 미끄럼 6종(담비 · 두꺼비 · 너구리 · 수달 · 멧토끼 · 삵) Run을 다시 구움 → 달리기 발 빠르기도 새 값.
            // 크기(앞뒤 길이 m)는 정한 것(Claude, 확인 필요): ②보다 작게, 호랑이는 크게, 곰은 숲 보스(4.5 m)와 헷갈리지 않게 작게
            (EnemySpecies.Badger, EnemyGrade.Animal, "Badger_Animal", 0.95f, 0f, Vector3.zero, null, new Vector3(0.19f, 0.99f, 0f)),
            (EnemySpecies.Wolf, EnemyGrade.Animal, "Wolf_Animal", 1.5f, 0f, Vector3.zero, null, new Vector3(0.44f, 2.46f, 0f)),
            (EnemySpecies.Fox, EnemyGrade.Animal, "Fox_Animal", 1.1f, 0f, Vector3.zero, null, new Vector3(0.34f, 1.52f, 0f)),
            (EnemySpecies.RaccoonDog, EnemyGrade.Animal, "RaccoonDog_Animal", 0.8f, 0f, Vector3.zero, null, new Vector3(0.16f, 2.44f, 0f)),
            (EnemySpecies.Hare, EnemyGrade.Animal, "Hare_Animal", 0.7f, 0f, Vector3.zero, null, new Vector3(0.25f, 3.31f, 0f)),
            (EnemySpecies.LeopardCat, EnemyGrade.Animal, "LeopardCat_Animal", 0.85f, 0f, Vector3.zero, null, new Vector3(0.34f, 4.37f, 0f)),
            (EnemySpecies.Marten, EnemyGrade.Animal, "Marten_Animal", 0.75f, 0f, Vector3.zero, null, new Vector3(0.13f, 4.11f, 0f)),
            (EnemySpecies.Boar, EnemyGrade.Animal, "Boar_Animal", 1.6f, 0f, Vector3.zero, null, new Vector3(0.39f, 1.81f, 3.06f)),
            (EnemySpecies.Goral, EnemyGrade.Animal, "Goral_Animal", 1.4f, 0f, Vector3.zero, null, new Vector3(0.50f, 2.29f, 3.66f)),
            (EnemySpecies.Tiger, EnemyGrade.Animal, "Tiger_Animal", 2.4f, 0f, Vector3.zero, null, new Vector3(0.77f, 4.32f, 5.29f)),
            (EnemySpecies.Bear, EnemyGrade.Animal, "Bear_Animal", 1.5f, 0f, Vector3.zero, null, new Vector3(0.54f, 2.59f, 3.55f)),
            (EnemySpecies.Toad, EnemyGrade.Animal, "Toad_Animal", 0.6f, 0f, Vector3.zero, null, new Vector3(0.03f, 0.92f, 0f)),
            (EnemySpecies.Otter, EnemyGrade.Animal, "Otter_Animal", 0.95f, 0f, Vector3.zero, null, new Vector3(0.11f, 2.79f, 0f)),
            // 3-12 ② 새 7종(2026-11-30): Blender 리그(Generic, ①과 같은 뼈 · 앞 -Y) · MutantNew/{file}.fbx + @동작 — rigged 칸이 MutantNew이면 그 폴더의 텍스처 · 동작을 쓴다.
            // 발 빠르기 = 감독이 Blender에서 잰 값(원본 크기, 걷기 · 달리기 · 돌진 m/s — 원본 크기에서 게임 이동 빠르기와 같게 구움). 크기를 바꾸면 모델 배율이 곱해져 재생 빠르기가 맞춰진다.
            // 크기(앞뒤 길이 m)는 정한 것(Claude, 확인 필요): ① × 약 1.2. 곰은 숲 보스(4.5 m)보다 훨씬 작게, 호랑이는 오염 지대 보스(6 m)보다 훨씬 작게
            (EnemySpecies.Wolf, EnemyGrade.Mutant, "Wolf_Mutant", 1.8f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/Wolf_Mutant.fbx", new Vector3(0.78f, 4.0f, 0f)),
            (EnemySpecies.LeopardCat, EnemyGrade.Mutant, "LeopardCat_Mutant", 1.0f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/LeopardCat_Mutant.fbx", new Vector3(0.54f, 4.8f, 0f)),
            (EnemySpecies.Marten, EnemyGrade.Mutant, "Marten_Mutant", 0.9f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/Marten_Mutant.fbx", new Vector3(0.30f, 5.2f, 0f)),
            (EnemySpecies.Otter, EnemyGrade.Mutant, "Otter_Mutant", 1.15f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/Otter_Mutant.fbx", new Vector3(0.19f, 3.0f, 0f)),
            (EnemySpecies.Goral, EnemyGrade.Mutant, "Goral_Mutant", 1.7f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/Goral_Mutant.fbx", new Vector3(0.48f, 2.8f, 10f)),
            (EnemySpecies.Tiger, EnemyGrade.Mutant, "Tiger_Mutant", 2.9f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/Tiger_Mutant.fbx", new Vector3(1.25f, 3.6f, 12f)),
            (EnemySpecies.Bear, EnemyGrade.Mutant, "BearCommon_Mutant", 1.8f, 0f, Vector3.zero, EnemyAnimationSetup.MutantNewFolder + "/BearCommon_Mutant.fbx", new Vector3(0.53f, 2.8f, 8.5f)),
            // 3-12 ③ 새 7종(2026-12-01): Blender에서 기존 E(Rigged/Badger_E)와 같은 Mixamo 뼈 33개(삵 · 담비 · 산양 · 수달은 꼬리 Tail1~3 더함)로 리깅한 실제 크기 모델 — 키를 여기 크기로 맞춘다(Humanoid).
            // 크기(키 m)는 정한 것(Claude, 확인 필요): ② 같은 종보다 조금 크게. 호랑이는 원본 2.75 m 그대로(② 2.9 m 길이와 나란히 보면 더 줄이면 ②보다 작아 보임, 오염 지대 보스 6 m보다 훨씬 작음), 곰은 숲 보스(4.5 m)보다 훨씬 작게
            (EnemySpecies.Wolf, EnemyGrade.Evolved, "Wolf_E", 2.0f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Wolf_E.fbx", Vector3.zero),
            (EnemySpecies.LeopardCat, EnemyGrade.Evolved, "LeopardCat_E", 1.25f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/LeopardCat_E.fbx", Vector3.zero),
            (EnemySpecies.Marten, EnemyGrade.Evolved, "Marten_E", 1.1f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Marten_E.fbx", Vector3.zero),
            (EnemySpecies.Goral, EnemyGrade.Evolved, "Goral_E", 2.0f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Goral_E.fbx", Vector3.zero),
            (EnemySpecies.Tiger, EnemyGrade.Evolved, "Tiger_E", 2.75f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Tiger_E.fbx", Vector3.zero),
            (EnemySpecies.Otter, EnemyGrade.Evolved, "Otter_E", 1.3f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Otter_E.fbx", Vector3.zero),
            (EnemySpecies.Bear, EnemyGrade.Evolved, "Bear_E", 2.2f, 0f, Vector3.zero, EnemyAnimationSetup.EvolvedNewFolder + "/Bear_E.fbx", Vector3.zero),
        };

        private struct Built
        {
            public GameObject root;
            public GameObject body;
            public GameObject spawnWarning;
            public float height;
            public float length;
            /// <summary>E 개체 리깅 모델일 때만(Animator · 머리 뼈 · 입 앞). 정적 모델 · 도형이면 비어 있다.</summary>
            public EnemyAnimationSetup.Rig rig;
        }

        public static EnemyRoster Run()
        {
            EnsureFolder("Assets/Game/Data", "Enemies");
            EnsureFolder("Assets/Game/Prefabs", "Enemies");
            EnsureFolder("Assets/Game/Art", "Enemies");

            Material warning = TestRoomSetup.LoadOrCreateUnlit(WarningMaterialPath, new Color(0.8f, 0.15f, 0.1f));
            Material stun = TestRoomSetup.LoadOrCreateUnlit($"{ArtFolder}/Stun.mat", new Color(1f, 0.85f, 0.2f));
            Material poison = TestRoomSetup.LoadOrCreateUnlit($"{ArtFolder}/Poison.mat", new Color(0.35f, 0.75f, 0.15f));
            Material spitMaterial = TestRoomSetup.LoadOrCreateUnlit($"{ArtFolder}/Spit.mat", new Color(0.55f, 0.95f, 0.2f));

            var badger = LoadOrCreate<BadgerTuning>("BadgerTuning");
            var boar = LoadOrCreate<BoarTuning>("BoarTuning");
            var hare = LoadOrCreate<HareTuning>("HareTuning");
            var toad = LoadOrCreate<ToadTuning>("ToadTuning");
            var raccoon = LoadOrCreate<RaccoonDogTuning>("RaccoonDogTuning");
            var fox = LoadOrCreate<FoxTuning>("FoxTuning");
            // 3-12 ① 동물 새 종: 행동은 기존 종의 수치 클래스 · 행동 클래스를 쓴다(값은 처음 만들 때만 넣고 덮어쓰지 않는다)
            var wolf = LoadOrCreate<BadgerTuning>("WolfTuning", EnemyAnimalTunings.Wolf);
            var leopardCat = LoadOrCreate<HareTuning>("LeopardCatTuning", EnemyAnimalTunings.LeopardCat);
            var marten = LoadOrCreate<HareTuning>("MartenTuning", EnemyAnimalTunings.Marten);
            var goral = LoadOrCreate<BoarTuning>("GoralTuning", EnemyAnimalTunings.Goral);
            var tiger = LoadOrCreate<BoarTuning>("TigerTuning", EnemyAnimalTunings.Tiger);
            var bear = LoadOrCreate<BoarTuning>("BearTuning", EnemyAnimalTunings.Bear);
            var otter = LoadOrCreate<ToadTuning>("OtterTuning", EnemyAnimalTunings.Otter);
            // E 개체 동작: 표의 구간대로 클립 자르기(수치 에셋의 시간에 맞춘 컨트롤러는 모델을 넣을 때 만든다)
            EnemyAnimationSetup.ImportClips((EnemySpecies.Badger, badger), (EnemySpecies.Boar, boar), (EnemySpecies.Hare, hare), (EnemySpecies.Toad, toad),
                (EnemySpecies.RaccoonDog, raccoon), (EnemySpecies.Fox, fox));
            PoisonPuddle puddle = BuildPuddle(poison);
            ToadSpit spit = BuildSpit(spitMaterial);

            EnemyRoster roster = LoadOrCreateRoster();
            AddMissingSpecies(roster);
            foreach (EnemyGrade grade in new[] { EnemyGrade.Mutant, EnemyGrade.Evolved, EnemyGrade.Animal })
            {
                SetPrefab(roster, EnemySpecies.Badger, grade, BuildBadger(EnemySpecies.Badger, badger, grade, warning));
                SetPrefab(roster, EnemySpecies.Boar, grade, BuildBoar(EnemySpecies.Boar, boar, grade, warning, stun));
                SetPrefab(roster, EnemySpecies.Hare, grade, BuildHare(EnemySpecies.Hare, hare, grade, warning));
                SetPrefab(roster, EnemySpecies.Toad, grade, BuildToad(EnemySpecies.Toad, toad, grade, warning, spit, puddle));
                SetPrefab(roster, EnemySpecies.RaccoonDog, grade, BuildRaccoonDog(raccoon, grade, warning));
                SetPrefab(roster, EnemySpecies.Fox, grade, BuildFox(fox, grade, warning));
            }
            // 새 종: ① 동물 · ② Mutant(MutantNew) · ③ E(EvolvedNew)는 모델이 있다. ③의 행동 · 수치는 StandIns(같은 행동 기존 종) ③의 것(대역이던 프리팹과 같은 공격)
            foreach (EnemyGrade grade in new[] { EnemyGrade.Mutant, EnemyGrade.Evolved, EnemyGrade.Animal })
            {
                // ② · ③는 리그(스킨 메시)가 든 모델이 있을 때만 만든다 — 없으면 아래 StandIns가 대신(도형으로 바꾸지 않음)
                bool Ready(EnemySpecies s) => grade == EnemyGrade.Animal || HasRiggedModel(s, grade);
                bool e = grade == EnemyGrade.Evolved;
                if (Ready(EnemySpecies.Wolf)) SetPrefab(roster, EnemySpecies.Wolf, grade, BuildBadger(EnemySpecies.Wolf, e ? badger : wolf, grade, warning));
                if (Ready(EnemySpecies.LeopardCat)) SetPrefab(roster, EnemySpecies.LeopardCat, grade, BuildHare(EnemySpecies.LeopardCat, e ? hare : leopardCat, grade, warning));
                if (Ready(EnemySpecies.Marten)) SetPrefab(roster, EnemySpecies.Marten, grade, BuildHare(EnemySpecies.Marten, e ? hare : marten, grade, warning));
                if (Ready(EnemySpecies.Goral)) SetPrefab(roster, EnemySpecies.Goral, grade, BuildBoar(EnemySpecies.Goral, e ? boar : goral, grade, warning, stun));
                if (Ready(EnemySpecies.Tiger)) SetPrefab(roster, EnemySpecies.Tiger, grade, BuildBoar(EnemySpecies.Tiger, e ? boar : tiger, grade, warning, stun));
                if (Ready(EnemySpecies.Bear)) SetPrefab(roster, EnemySpecies.Bear, grade, BuildBoar(EnemySpecies.Bear, e ? boar : bear, grade, warning, stun));
                if (Ready(EnemySpecies.Otter)) SetPrefab(roster, EnemySpecies.Otter, grade, BuildToad(EnemySpecies.Otter, e ? toad : otter, grade, warning, spit, puddle));
            }
            foreach ((EnemySpecies species, EnemySpecies standIn) in StandIns)
            {
                if (!HasRiggedModel(species, EnemyGrade.Evolved))
                {
                    Debug.LogWarning($"[EnemySetup] {species} ③: 리그가 든 모델이 없어(스킨 메시 없음) 같은 행동 {standIn} ③가 대신합니다.");
                    SetPrefab(roster, species, EnemyGrade.Evolved, LoadPrefab(standIn, EnemyGrade.Evolved));
                }
                if (HasRiggedModel(species, EnemyGrade.Mutant)) continue;
                Debug.LogWarning($"[EnemySetup] {species} ②: 리그가 든 모델이 없어(스킨 메시 없음) 같은 행동 {standIn} ②가 대신합니다.");
                SetPrefab(roster, species, EnemyGrade.Mutant, LoadPrefab(standIn, EnemyGrade.Mutant));
            }
            // ⑤ 수트 사격병(3-14): Evolution 경비병(늑대 ⑤ 모델 · Humanoid 동작 · 미래형 소총) — 구성 표의 ⑤ 칸을 채운다
            SuitShooterSetup.Run(roster, warning);
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemySetup] 적 13종(①②③, 새 7종 ③은 같은 행동 기존 종의 공격 · 동작) 프리팹 39개 · 구성 표: " + RosterPath);
            return roster;
        }



        internal static GameObject LoadPrefab(EnemySpecies species, EnemyGrade grade)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(species, grade));
        }

        /// <summary>표의 리깅 모델(rigged 칸)에 스킨 메시가 있는가(② 새 7종 — 뼈 없이 내보낸 파일은 거른다).</summary>
        internal static bool HasRiggedModel(EnemySpecies species, EnemyGrade grade)
        {
            int index = System.Array.FindIndex(Models, m => m.species == species && m.grade == grade);
            if (index < 0 || string.IsNullOrEmpty(Models[index].rigged)) return false;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models[index].rigged);
            return model != null && model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }


        private static string PathFor(EnemySpecies species, EnemyGrade grade)
        {
            return $"{PrefabFolder}/{species}_{EnemyRoster.GradeLabel(grade)}.prefab";
        }

        // ---------- 종마다 ----------

        private static GameObject BuildBadger(EnemySpecies species, BadgerTuning tuning, EnemyGrade grade, Material warning)
        {
            Built built = BuildShape(species, grade, tuning);
            float halfAngle = Mathf.Min(tuning.hitAngle, 180f) * 0.5f * Mathf.Deg2Rad;
            float width = 2f * tuning.hitRange * Mathf.Sin(halfAngle);
            GameObject attack = TestRoomSetup.FlatMarker(built.root.transform, "AttackWarning", PrimitiveType.Cube,
                new Vector3(0f, 0f, tuning.hitRange * 0.5f), new Vector3(width, 0.005f, tuning.hitRange), warning);

            SerializedObject fields = Wire<Badger>(built, grade, tuning, warning);
            fields.FindProperty("attackWarning").objectReferenceValue = attack;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, species, grade);
        }

        private static GameObject BuildBoar(EnemySpecies species, BoarTuning tuning, EnemyGrade grade, Material warning, Material stun)
        {
            Built built = BuildShape(species, grade, tuning);
            Transform root = built.root.transform;
            GameObject lane = TestRoomSetup.FlatMarker(root, "LaneWarning", PrimitiveType.Cube,
                new Vector3(0f, 0f, tuning.chargeDistance * 0.5f), new Vector3(tuning.hitRadius * 2f, 0.005f, tuning.chargeDistance), warning);
            GameObject slam = TestRoomSetup.FlatMarker(root, "SlamWarning", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(tuning.slamRadius * 2f, 0.005f, tuning.slamRadius * 2f), warning);

            var mark = new GameObject("StunMark");
            mark.transform.SetParent(root, false);
            mark.transform.localPosition = new Vector3(0f, built.height + 0.35f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI * 2f / 3f;
                GameObject star = Primitive(PrimitiveType.Sphere, $"Star{i + 1}", mark.transform,
                    new Vector3(Mathf.Cos(angle) * 0.4f, 0f, Mathf.Sin(angle) * 0.4f), Vector3.one * 0.18f, stun);
                star.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            SerializedObject fields = Wire<Boar>(built, grade, tuning, warning);
            fields.FindProperty("laneWarning").objectReferenceValue = lane;
            fields.FindProperty("slamWarning").objectReferenceValue = slam;
            fields.FindProperty("stunMark").objectReferenceValue = mark;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, species, grade);
        }

        private static GameObject BuildHare(EnemySpecies species, HareTuning tuning, EnemyGrade grade, Material warning)
        {
            Built built = BuildShape(species, grade, tuning);
            GameObject landing = TestRoomSetup.FlatMarker(built.root.transform, "LandingWarning", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(1f, 0.005f, 1f), warning);

            SerializedObject fields = Wire<Hare>(built, grade, tuning, warning);
            fields.FindProperty("landingWarning").objectReferenceValue = landing;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, species, grade);
        }

        private static GameObject BuildToad(EnemySpecies species, ToadTuning tuning, EnemyGrade grade, Material warning, ToadSpit spit, PoisonPuddle puddle)
        {
            Built built = BuildShape(species, grade, tuning);
            Transform root = built.root.transform;
            int count = Mathf.Max(1, tuning.fanShots);
            var targets = new GameObject[count];
            for (int i = 0; i < count; i++)
            {
                targets[i] = TestRoomSetup.FlatMarker(root, $"TargetWarning{i + 1}", PrimitiveType.Cylinder, Vector3.zero, new Vector3(1f, 0.005f, 1f), warning);
            }
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(built.body.transform, false);
            muzzle.localPosition = new Vector3(0f, built.height * 0.75f, built.length * 0.5f);
            if (built.rig.head != null)
            {
                // 리깅 모델: 입 앞에 두고 머리 뼈에 붙인다(내지르는 동작을 따라간다)
                muzzle.position = built.body.transform.TransformPoint(built.rig.mouth);
                muzzle.SetParent(built.rig.head, true);
            }

            SerializedObject fields = Wire<Toad>(built, grade, tuning, warning);
            fields.FindProperty("spitPrefab").objectReferenceValue = spit;
            fields.FindProperty("puddlePrefab").objectReferenceValue = puddle;
            fields.FindProperty("muzzle").objectReferenceValue = muzzle;
            SerializedProperty array = fields.FindProperty("targetWarnings");
            array.arraySize = count;
            for (int i = 0; i < count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, species, grade);
        }

        private static GameObject BuildRaccoonDog(RaccoonDogTuning tuning, EnemyGrade grade, Material warning)
        {
            Built built = BuildShape(EnemySpecies.RaccoonDog, grade, tuning);
            float halfAngle = Mathf.Min(tuning.hitAngle, 180f) * 0.5f * Mathf.Deg2Rad;
            float width = 2f * tuning.hitRange * Mathf.Sin(halfAngle);
            GameObject attack = TestRoomSetup.FlatMarker(built.root.transform, "AttackWarning", PrimitiveType.Cube,
                new Vector3(0f, 0f, tuning.hitRange * 0.5f), new Vector3(width, 0.005f, tuning.hitRange), warning);

            SerializedObject fields = Wire<RaccoonDog>(built, grade, tuning, warning);
            fields.FindProperty("attackWarning").objectReferenceValue = attack;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, EnemySpecies.RaccoonDog, grade);
        }

        private static GameObject BuildFox(FoxTuning tuning, EnemyGrade grade, Material warning)
        {
            Built built = BuildShape(EnemySpecies.Fox, grade, tuning);
            GameObject lane = TestRoomSetup.FlatMarker(built.root.transform, "LungeWarning", PrimitiveType.Cube,
                new Vector3(0f, 0f, tuning.lungeDistance * 0.5f), new Vector3(tuning.hitRadius * 2f, 0.005f, tuning.lungeDistance), warning);

            SerializedObject fields = Wire<Fox>(built, grade, tuning, warning);
            fields.FindProperty("lungeWarning").objectReferenceValue = lane;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save(built, EnemySpecies.Fox, grade);
        }

        private static PoisonPuddle BuildPuddle(Material material)
        {
            GameObject root = Primitive(PrimitiveType.Cylinder, "PoisonPuddle", null, Vector3.zero, new Vector3(1f, 0.01f, 1f), material);
            root.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            root.AddComponent<PoisonPuddle>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/PoisonPuddle.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<PoisonPuddle>();
        }

        private static ToadSpit BuildSpit(Material material)
        {
            GameObject root = Primitive(PrimitiveType.Sphere, "ToadSpit", null, Vector3.zero, Vector3.one * 0.35f, material);
            root.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            root.AddComponent<ToadSpit>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/ToadSpit.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<ToadSpit>();
        }

        // ---------- 공통 ----------

        /// <summary>뿌리(충돌 · NavMeshAgent) + Body(임시 도형) + 나타나기 예고. 피벗은 발밑, 앞은 +z.</summary>
        /// <summary>뿌리(충돌 · NavMeshAgent) + Body(VARCO 모델, 없으면 임시 도형) + 나타나기 예고. 피벗은 발밑, 앞은 +z.</summary>
        private static Built BuildShape(EnemySpecies species, EnemyGrade grade, EnemyTuning tuning)
        {
            var (_, color, mutantLook, evolved, animalLook) = LookOf(species);
            Vector3 mutant = grade == EnemyGrade.Animal ? animalLook : mutantLook;
            bool upright = grade == EnemyGrade.Evolved;
            string label = EnemyRoster.GradeLabel(grade);

            var root = new GameObject($"{species}_{label}");
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            bool hasModel = TryBuildModel(species, grade, tuning, body.transform, out EnemyAnimationSetup.Rig rig);
            Material material = null;
            if (!hasModel)
            {
                Debug.LogWarning($"[EnemySetup] {species}_{label}: VARCO 모델 또는 텍스처가 없어 임시 도형으로 만듭니다({ModelFolder} 확인).");
                Color tint = upright ? Color.Lerp(color, EvolvedTint, 0.3f) : color;
                material = TestRoomSetup.LoadOrCreateLit($"{ArtFolder}/{species}_{label}.mat", tint);
                TestRoomSetup.EnableFlash(material);
            }

            float height, length, radius;
            var capsule = root.AddComponent<CapsuleCollider>();
            if (upright)
            {
                float d = evolved.x, h = evolved.y;
                height = h;
                length = d;
                radius = d * 0.5f;
                if (!hasModel)
                {
                    Primitive(PrimitiveType.Capsule, "Torso", body.transform, new Vector3(0f, h * 0.55f, 0f), new Vector3(d, h * 0.35f, d), material);
                    Primitive(PrimitiveType.Sphere, "Head", body.transform, new Vector3(0f, h - d * 0.3f, 0f), Vector3.one * d * 0.6f, material);
                    Primitive(PrimitiveType.Cube, "Snout", body.transform, new Vector3(0f, h - d * 0.32f, d * 0.32f), new Vector3(d * 0.3f, d * 0.18f, d * 0.3f), material);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Primitive(PrimitiveType.Cube, side < 0 ? "LegL" : "LegR", body.transform,
                            new Vector3(side * d * 0.22f, h * 0.16f, 0f), new Vector3(d * 0.22f, h * 0.32f, d * 0.22f), material);
                    }
                }
                capsule.direction = 1;
                capsule.height = h;
                capsule.radius = radius;
                capsule.center = new Vector3(0f, h * 0.5f, 0f);
            }
            else
            {
                float w = mutant.x, bodyHeight = mutant.y, l = mutant.z;
                float leg = bodyHeight * 0.45f;
                height = leg + bodyHeight;
                length = l;
                radius = Mathf.Max(w, height) * 0.5f;
                if (!hasModel)
                {
                    float torsoY = leg + bodyHeight * 0.5f;
                    // 캡슐을 눕혀 앞뒤(z)로 길게: 회전한 캡슐의 길이 = 2 × 크기 y
                    GameObject torso = Primitive(PrimitiveType.Capsule, "Torso", body.transform, new Vector3(0f, torsoY, 0f), new Vector3(w, l * 0.5f, bodyHeight), material);
                    torso.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Primitive(PrimitiveType.Sphere, "Head", body.transform, new Vector3(0f, leg + bodyHeight * 0.75f, l * 0.45f), Vector3.one * bodyHeight * 0.7f, material);
                    Primitive(PrimitiveType.Cube, "Snout", body.transform, new Vector3(0f, leg + bodyHeight * 0.65f, l * 0.45f + bodyHeight * 0.38f),
                        new Vector3(w * 0.3f, bodyHeight * 0.25f, bodyHeight * 0.35f), material);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i % 2 == 0 ? -1f : 1f) * w * 0.3f;
                        float z = (i < 2 ? 1f : -1f) * l * 0.3f;
                        Primitive(PrimitiveType.Cube, $"Leg{i + 1}", body.transform, new Vector3(x, leg * 0.5f, z), new Vector3(w * 0.18f, leg, w * 0.18f), material);
                    }
                }
                capsule.direction = 2;
                capsule.radius = Mathf.Min(radius, l * 0.5f);
                capsule.height = l + bodyHeight * 0.4f;
                capsule.center = new Vector3(0f, height * 0.5f, 0f);
            }

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = Mathf.Clamp(Mathf.Max(radius, length * 0.35f), 0.25f, 0.6f);
            agent.height = height;
            agent.baseOffset = 0f;
            agent.enabled = false; // 나타날 때 켠다. NavMesh를 굽기 전에 켜지면 경고가 난다

            float ring = Mathf.Max(1.2f, Mathf.Max(length, radius * 2f) * 1.3f);
            GameObject spawnWarning = TestRoomSetup.FlatMarker(root.transform, "SpawnWarning", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(ring, 0.005f, ring), AssetDatabase.LoadAssetAtPath<Material>(WarningMaterialPath));

            return new Built { root = root, body = body, spawnWarning = spawnWarning, height = height, length = length, rig = rig };
        }

        /// <summary>
        /// Body 아래에 VARCO 모델을 <c>Model</c>(크기 · 회전 · 위치 보정을 담는 그릇) → 모델 인스턴스로 넣는다.
        /// 모델 · 텍스처가 하나라도 없으면 아무것도 넣지 않고 false. 모델에는 충돌체가 없다(가져오기에서 끈다).
        /// </summary>
        private static bool TryBuildModel(EnemySpecies species, EnemyGrade grade, EnemyTuning tuning, Transform body, out EnemyAnimationSetup.Rig rig)
        {
            rig = default;
            int index = System.Array.FindIndex(Models, m => m.species == species && m.grade == grade);
            if (index < 0) return false;
            var entry = Models[index];
            if (grade == EnemyGrade.Animal)
            {
                // ① 동물: Animal 폴더의 리그 + 동작(정적 모델 대신은 없다 — 없으면 도형)
                Material animalSkin = LoadModelMaterial(entry.file, EnemyAnimationSetup.AnimalFolder, keepGivenMetallic: true);
                if (animalSkin != null && EnemyAnimationSetup.TryBuildAnimal(species, entry.file, entry.feet, entry.size, entry.yaw, entry.offset, animalSkin, tuning, body, out rig)) return true;
                rig = default;
                return false;
            }
            if (grade == EnemyGrade.Evolved)
            {
                // 두 발: 리깅 모델 + 동작(같은 텍스처 · 재질). 리깅 파일이 없으면 아래 정적 모델로
                // ③ 새 7종: EvolvedNew 폴더의 텍스처 — 재질은 기존 E와 같은 방식(금속/매끄러움 맵을 ORM에서 만든다, 털 · 가죽이라 금속감은 거의 뺀다)
                bool evolvedNew = entry.rigged != null && entry.rigged.StartsWith(EnemyAnimationSetup.EvolvedNewFolder + "/");
                Material skin = evolvedNew ? LoadModelMaterial(entry.file, EnemyAnimationSetup.EvolvedNewFolder, keepGivenMetallic: false) : LoadModelMaterial(entry.file);
                if (skin != null && EnemyAnimationSetup.TryBuild(species, entry.file, entry.rigged, entry.size, entry.yaw, entry.offset, skin, tuning, body, out rig)) return true;
                rig = default;
                if (evolvedNew) return false; // 정적 모델 대신은 없다(리그 모델이 없으면 Run이 대역 프리팹을 쓴다)
            }
            else
            {
                // 네 발: 리깅 모델(Generic) + 동작. 리깅 파일이 없으면 아래 정적 모델로
                if (entry.rigged != null && entry.rigged.StartsWith(EnemyAnimationSetup.MutantNewFolder + "/"))
                {
                    // ② 새 7종: MutantNew 폴더의 텍스처(감독이 넣은 금속/매끄러움 맵 그대로) · 동작 — 정적 모델 대신은 없다(없으면 도형)
                    Material newSkin = LoadModelMaterial(entry.file, EnemyAnimationSetup.MutantNewFolder, keepGivenMetallic: true);
                    if (newSkin != null && EnemyAnimationSetup.TryBuildMutantNew(species, entry.file, entry.feet, entry.size, entry.yaw, entry.offset, newSkin, tuning, body, out rig)) return true;
                    rig = default;
                    return false;
                }
                Material skin = LoadModelMaterial(entry.file);
                if (skin != null && EnemyAnimationSetup.TryBuildMutant(species, entry.file, entry.rigged, entry.feet, entry.size, entry.yaw, entry.offset, skin, tuning, body, out rig)) return true;
                rig = default;
            }
            string path = $"{ModelFolder}/{entry.file}.fbx";
            if (path == entry.rigged) return false; // 리깅 모델 파일을 정적 모델 설정으로 바꾸지 않는다(도형으로)
            if (!VillageHouseArt.ConfigureStaticModel(path)) return false;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Material material = LoadModelMaterial(entry.file);
            if (asset == null || material == null) return false;

            var holder = new GameObject("Model").transform;
            holder.SetParent(body, false);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Object.DestroyImmediate(holder.gameObject);
                return false;
            }
            foreach (Renderer r in renderers)
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            // 크기: 돌린 뒤 재서 Mutant는 앞뒤 길이, E 개체는 키를 맞춘다. 피벗: 바닥 가운데를 발밑으로
            holder.localRotation = Quaternion.Euler(0f, entry.yaw, 0f);
            Bounds local = VillageSetup.LocalBounds(body, renderers);
            float measured = grade == EnemyGrade.Evolved ? local.size.y : local.size.z;
            holder.localScale = Vector3.one * (entry.size / Mathf.Max(0.001f, measured));
            local = VillageSetup.LocalBounds(body, renderers);
            holder.localPosition = new Vector3(-local.center.x, -local.min.y, -local.center.z) + entry.offset;
            return true;
        }

        /// <summary>모델 재질(URP Lit: 알베도 · 노멀 · ORM에서 만든 금속/매끄러움, HitFlash용 발광 켬). 텍스처가 없으면 null.</summary>
        private static Material LoadModelMaterial(string file) => LoadModelMaterial(file, ModelFolder, keepGivenMetallic: false);

        /// <param name="folder">{file}_tex가 있는 폴더(① 동물 = Animal)</param>
        /// <param name="keepGivenMetallic">금속/매끄러움 맵이 이미 있으면(① 동물은 감독이 넣어 둠) 그것을 쓰고 다시 만들지 않는다</param>
        private static Material LoadModelMaterial(string file, string folder, bool keepGivenMetallic)
        {
            string textureFolder = $"{folder}/{file}_tex";
            string albedoPath = $"{textureFolder}/{file}_0_Image_0.png";
            string ormPath = $"{textureFolder}/{file}_1_Image_1.png";
            string normalPath = $"{textureFolder}/{file}_2_Image_2.png";
            if (AssetImporter.GetAtPath(albedoPath) == null || AssetImporter.GetAtPath(ormPath) == null || AssetImporter.GetAtPath(normalPath) == null) return null;
            EnsureFolder(ModelFolder, "Materials");

            Texture2D albedo = VillageHouseArt.ConfigureTexture(albedoPath, srgb: true, ModelAlbedoSize, normal: false);
            Texture2D normalMap = VillageHouseArt.ConfigureTexture(normalPath, srgb: false, ModelDetailSize, normal: true);
            // ORM 원본(선형)은 금속 맵을 만드는 데만 쓴다(재질에는 안 들어간다) — 작게 가져온다
            VillageHouseArt.ConfigureTexture(ormPath, srgb: false, 256, normal: false);
            string metallicPath = $"{textureFolder}/{file}_MetallicSmoothness.png";
            Texture2D metallic = keepGivenMetallic && AssetImporter.GetAtPath(metallicPath) != null
                ? VillageHouseArt.ConfigureTexture(metallicPath, srgb: false, ModelDetailSize, normal: false, keepAlpha: true)
                : VillageHouseArt.MetallicSmoothness(ormPath, metallicPath, ModelMetallicScale, ModelSmoothnessScale, ModelDetailSize);

            string path = $"{ModelMaterialFolder}/{file}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MainTex", albedo);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", metallic);
            material.SetFloat("_Smoothness", 1f); // 맵의 알파 × 이 값
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.enableInstancing = true; // 같은 적 여러 마리
            TestRoomSetup.EnableFlash(material); // HitFlash가 프로퍼티 블록으로 발광을 켠다
            return material;
        }


        private static SerializedObject Wire<T>(Built built, EnemyGrade grade, EnemyTuning tuning, Material warning) where T : Enemy
        {
            var health = built.root.AddComponent<Health>();
            var flash = built.root.AddComponent<HitFlash>();
            var fields = new SerializedObject(built.root.AddComponent<T>());
            fields.FindProperty("grade").enumValueIndex = (int)grade;
            fields.FindProperty("health").objectReferenceValue = health;
            fields.FindProperty("flash").objectReferenceValue = flash;
            fields.FindProperty("body").objectReferenceValue = built.body;
            fields.FindProperty("spawnWarning").objectReferenceValue = built.spawnWarning;
            fields.FindProperty("animator").objectReferenceValue = built.rig.animator;
            fields.FindProperty("tuning").objectReferenceValue = tuning;
            return fields;
        }

        private static GameObject Save(Built built, EnemySpecies species, EnemyGrade grade)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(built.root, PathFor(species, grade));
            Object.DestroyImmediate(built.root);
            return prefab;
        }

        private static GameObject Primitive(PrimitiveType shape, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.name = name;
            if (parent != null) part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part;
        }

        private static (EnemySpecies species, Color color, Vector3 mutant, Vector2 evolved, Vector3 animal) LookOf(EnemySpecies species)
        {
            foreach (var look in Looks)
            {
                if (look.species == species) return look;
            }
            throw new System.ArgumentException($"모양 표에 {species}가 없습니다.");
        }

        private static void SetPrefab(EnemyRoster roster, EnemySpecies species, EnemyGrade grade, GameObject prefab)
        {
            for (int i = 0; i < roster.species.Length; i++)
            {
                if (roster.species[i].species != species) continue;
                if (grade == EnemyGrade.Evolved) roster.species[i].evolvedPrefab = prefab;
                else if (grade == EnemyGrade.Animal) roster.species[i].animalPrefab = prefab;
                else roster.species[i].mutantPrefab = prefab;
                return;
            }
            Debug.LogWarning($"[EnemySetup] 구성 표에 {species} 줄이 없어 프리팹을 넣지 못했습니다.");
        }

        private static T LoadOrCreate<T>(string name, System.Action<T> init = null) where T : ScriptableObject
        {
            string path = $"{TuningFolder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                EditorUtility.SetDirty(asset); // 새로 생긴 필드를 파일에 남긴다
                return asset;
            }
            var created = ScriptableObject.CreateInstance<T>();
            init?.Invoke(created); // 처음 만들 때만(이후 값은 에셋이 기준)
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        /// <summary>
        /// 구성 표에 없는 종 줄을 기본값(EnemyRoster의 초기값)으로 끝에 더한다(새 종). 이미 있는 줄 · 단계 비중은 건드리지 않는다.
        /// </summary>
        private static void AddMissingSpecies(EnemyRoster roster)
        {
            var defaults = ScriptableObject.CreateInstance<EnemyRoster>();
            var list = new System.Collections.Generic.List<EnemyRoster.SpeciesEntry>(roster.species);
            foreach (EnemyRoster.SpeciesEntry entry in defaults.species)
            {
                if (roster.TryGetEntry(entry.species, out _)) continue;
                list.Add(entry);
                Debug.Log($"[EnemySetup] 구성 표에 {entry.species} 줄을 더했습니다(자리 {entry.slots} · 떼 {entry.groupMin}~{entry.groupMax}).");
            }
            Object.DestroyImmediate(defaults);
            if (list.Count != roster.species.Length) roster.species = list.ToArray();
        }

        private static EnemyRoster LoadOrCreateRoster()
        {
            var roster = AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
            if (roster != null) return roster;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<EnemyRoster>(), RosterPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<EnemyRoster>(RosterPath);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
