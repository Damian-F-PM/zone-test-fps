using System.Linq;
using System.Collections.Generic;
using Strefa.Body;
using Strefa.Editor.Inventory;
using Strefa.Inventory;
using Strefa.Player;
using Strefa.Vitals;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Składa gracza: manekin Humanoid z Avatarem, CharacterController, sterowanie, nogi,
    /// FirstPersonBodySolver (tułów, szyja, głowa, broń w dołku, IK rąk, palce, kamera w oczach) i karabinek.
    /// Punkty (oko, dołek, podpowiedzi łokci) są dziećmi kości Humanoid, więc działają z dowolnym modelem.
    /// </summary>
    public static class PlayerBuilder
    {
        public const string WeaponHolderName = "WeaponHolder";
        public const string EyePointName = "EyePoint";
        public const string ShoulderPocketName = "ShoulderPocket";
        public const string LeftHandRestName = "LeftHandRest";
        public const string MagazinePouchName = "MagazinePouch";

        /// <summary>Cel lewego nadgarstka przy ładownicy (z przodu po lewej, na kości Spine): palce w dół do ładownicy.</summary>
        public static readonly Vector3 MagazinePouchOffset = new Vector3(-0.10f, 0.09f, 0.20f);

        /// <summary>Oko względem kości głowy (staw u podstawy czaszki, oko wyżej i z przodu: obrót głowy przesuwa kamerę).
        /// W świecie 1,74 m i 10 cm przed osią tułowia, jak przed przeniesieniem stawu głowy z MPFB.</summary>
        public static readonly Vector3 EyeOffset = new Vector3(0f, 0.025f, 0.052f);
        /// <summary>Dołek strzelecki (prawa strona klatki, przy obojczyku) względem UpperChest.</summary>
        public static readonly Vector3 ShoulderPocketOffset = new Vector3(0.14f, 0.08f, 0.12f);

        /// <summary>Obojczyki lekko do przodu, żeby lewa ręka sięgała łoża.</summary>
        public const float LeftShoulderForward = 45f;
        public const float RightShoulderForward = 15f;

        public static GameObject Build(Material material, WeaponDefinition weaponDefinition = null, Material weaponMaterial = null,
            Material sightsMaterial = null, Avatar avatar = null, ItemCatalog catalog = null, Material gearMaterial = null,
            GameObject bodyModel = null, bool saveBodyMeshes = false, BodyProportionsPreset proportions = null)
        {
            // Z modelem ciała: szkielet manekina bez klocków, mesh przepięty na jego kości w T-pozie.
            var player = MannequinBuilder.Build("Player", material, boxes: bodyModel == null);
            var root = player.transform;
            var body = bodyModel != null ? BodyMeshBinder.Attach(player, bodyModel, material, saveBodyMeshes) : null;
            // Wymiary postaci: siatki związane w T-pozie 1:1, dopiero teraz szkielet i kształty dostają wymiary z presetu.
            var (joints, shapes) = MannequinBuilder.ShapeBones(player);
            var shape = player.AddComponent<BodyShape>();
            shape.Configure(joints, shapes, proportions);
            float sizeRatio = shape.Proportions.Stature / BodyProportions.Default.Stature;
            float hipRatio = shape.Pose.Joint(HumanBodyBones.Hips).y / SkeletonLayout.Bones[0].LocalPosition.y;
            var animator = player.AddComponent<Animator>();
            animator.avatar = avatar != null ? avatar : MannequinBuilder.BuildAvatar(player);
            animator.applyRootMotion = false;

            Transform Bone(HumanBodyBones b) => MannequinBuilder.FindBone(player, b);

            // Obojczyki do przodu dopiero po zbudowaniu Avatara (Avatar wymaga T-pozy).
            Bone(HumanBodyBones.LeftShoulder).localRotation = Quaternion.Euler(0f, LeftShoulderForward, 0f);
            Bone(HumanBodyBones.RightShoulder).localRotation = Quaternion.Euler(0f, -RightShoulderForward, 0f);

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f * sizeRatio;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 0.9f * sizeRatio, 0f);
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            var input = player.AddComponent<PlayerInputReader>();
            var motor = player.AddComponent<PlayerMotor>();
            var look = player.AddComponent<LookController>();

            // Kamera nie jest dzieckiem głowy: solver ustawia ją co klatkę w punkcie oka.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(root, false);
            camGo.transform.localPosition = new Vector3(0f, 1.74f, 0.10f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            camGo.AddComponent<AudioListener>();

            motor.Configure(input, look);
            look.Configure(input, motor, camGo.transform);

            var upperChest = Bone(HumanBodyBones.UpperChest);
            var eye = Point(EyePointName, Bone(HumanBodyBones.Head), EyeOffset);
            var pocket = Point(ShoulderPocketName, upperChest, ShoulderPocketOffset);
            var rightHint = Point("RightElbowHint", upperChest, new Vector3(0.45f, -0.35f, -0.10f));
            var leftHint = Point("LeftElbowHint", upperChest, new Vector3(-0.30f, -0.45f, 0.25f));
            var leftRest = Point(LeftHandRestName, root, new Vector3(-0.22f, 0.95f * hipRatio, 0.08f), Quaternion.Euler(0f, 0f, 90f));

            var holder = new GameObject(WeaponHolderName).transform;
            holder.SetParent(root, false);
            holder.position = pocket.position;
            var definition = weaponDefinition != null ? weaponDefinition : WeaponBuilder.CreateCarbineDefinition();
            var weapon = WeaponBuilder.BuildCarbine(definition, weaponMaterial != null ? weaponMaterial : material, sightsMaterial != null ? sightsMaterial : material);
            weapon.transform.SetParent(holder, false);

            var handler = player.AddComponent<WeaponHandler>();
            handler.Configure(input, look, motor, holder, weapon, pocket);
            var shooter = player.AddComponent<WeaponShooter>();
            shooter.Configure(input, handler);
            player.AddComponent<MalfunctionSystem>().Configure(shooter);

            // Ładownica na magazynki: klocek z przodu tułowia po lewej i cel dłoni nad nim (wnętrze dłoni do ciała, palce w dół).
            // Z katalogiem magazynki są w ładownicach ekwipunku; punkt zostaje jako cel awaryjny.
            var spineBone = Bone(HumanBodyBones.Spine);
            if (catalog == null)
                GreyboxFactory.VisualBox("MagazinePouchBox", spineBone, new Vector3(-0.10f, 0f, 0.155f), new Vector3(0.08f, 0.12f, 0.05f),
                    Quaternion.identity, weaponMaterial != null ? weaponMaterial : material);
            var pouch = Point(MagazinePouchName, spineBone, MagazinePouchOffset, Quaternion.LookRotation(Vector3.right, Vector3.forward));
            var reload = player.AddComponent<ReloadController>();
            reload.Configure(input, handler, Bone(HumanBodyBones.LeftHand), pouch);

            var legs = player.AddComponent<BodyRigController>();
            legs.Configure(look, motor, MannequinBuilder.FindDeep(root, MannequinBuilder.ArmatureName),
                Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.RightUpperLeg),
                Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.RightLowerLeg),
                HiddenFromCamera(Bone(HumanBodyBones.Head), Bone(HumanBodyBones.Neck), body));

            // Stopy na ziemi: krok proceduralny i IK nóg (po BodyRigController, przed solverem góry ciała).
            player.AddComponent<FootPlacement>().Configure(motor, look, MannequinBuilder.FindDeep(root, MannequinBuilder.ArmatureName),
                Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot),
                Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));

            // Skręt ramion po solverach (siatka przedramienia idzie za skrętem dłoni).
            MannequinBuilder.AddArmTwist(player);

            var solver = player.AddComponent<FirstPersonBodySolver>();
            solver.ConfigurePoints(look, handler, camGo.transform, eye, pocket, rightHint, leftHint, leftRest);
            solver.ConfigureBones(
                new[] { Bone(HumanBodyBones.Spine), Bone(HumanBodyBones.Chest), upperChest },
                Bone(HumanBodyBones.Neck), Bone(HumanBodyBones.Head),
                Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand),
                Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand),
                FingerBones(player, right: true), FingerBones(player, right: false));
            player.AddComponent<LeanController>().Configure(input, motor, look, solver);

            var equipment = AddEquipment(player, animator, catalog, gearMaterial != null ? gearMaterial : material);
            var pockets = player.AddComponent<PocketInteraction>();
            pockets.Configure(input, look, handler, reload, equipment, cam, Bone(HumanBodyBones.LeftHand), leftRest, eye);
            pockets.SetBodySolver(solver);
            // Przedramię (Tab): urządzenia naręczne na lewym przedramieniu, zegar gry.
            player.AddComponent<Strefa.World.GameTime>();
            player.AddComponent<ForearmView>().Configure(equipment, Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand), eye, gearMaterial != null ? gearMaterial : material);
            if (catalog != null)
            {
                var supply = player.AddComponent<MagazineSupply>();
                supply.Configure(equipment, handler, reload, catalog.Get<MagazineDefinition>("mag_stanag30"));
                var backpack = player.AddComponent<BackpackHandling>();
                backpack.Configure(input, equipment, pockets, reload, handler, motor);
                backpack.SetLook(look);
                pockets.SetHandsAndSources(Bone(HumanBodyBones.RightHand), supply, backpack);
            }

            // Statusy gracza (tętno, zmęczenie) i kołysanie broni od nich.
            var vitals = player.AddComponent<PlayerVitals>();
            vitals.Configure(input, motor, handler, equipment);
            player.AddComponent<WeaponSway>().Configure(handler, vitals);

            // Rany (status w PlayerVitals, wejście dla świata) i hałas kroków.
            var wounds = player.AddComponent<PlayerWounds>();
            wounds.Configure(vitals);
            // Oględziny (I): opis ran słowami zamiast paska życia; świeże trafienie sprawdza się w kucnięciu.
            var inspection = player.AddComponent<WoundInspectionView>();
            inspection.Configure(input, wounds, motor);
            // Trafienia kulą: miejsce zależne od sprzętu, wstrząs, rana nieobejrzana do oględzin.
            player.AddComponent<PlayerHitReceiver>().Configure(wounds, equipment, inspection, catalog?.BallisticProtection);
            // Obóz (namiot, ognisko, wejście: F); ustawienia przypina generator sceny.
            player.AddComponent<Strefa.World.CampInteraction>().Configure(input, camGo.transform, pockets, vitals, wounds, motor, null);
            player.AddComponent<Strefa.World.FootstepNoise>().Configure(motor, vitals);

            // Ruch: obrys postaci ze sprzętem (przeciskanie, czołganie), plecak pchany przed sobą, przeskoki i wspinanie, upadki.
            var backpackHandling = player.GetComponent<BackpackHandling>();
            var envelope = player.AddComponent<GearEnvelope>();
            envelope.Configure(motor, equipment);
            player.AddComponent<PackDrag>().Configure(input, motor, equipment, envelope, backpackHandling, handler, pockets);
            player.AddComponent<TraversalController>().Configure(input, motor, look, equipment, vitals, handler, pockets, backpackHandling);

            // Drzwi: F (wytrych, łom z lewej dłoni), K kopniak.
            player.AddComponent<Strefa.World.DoorInteraction>().Configure(input, camGo.transform, pockets, motor, vitals);
            // Przeszukanie ciał przeciwników: kucnij przy martwym, F (mrugnięcie, ciało na plecach, gracz klęka obok; kieszeń wzrokiem i F, E / Q obraca ciało).
            player.AddComponent<Strefa.Enemies.BodySearch>().Configure(input, look, motor, camGo.transform, pockets, equipment);
            // Jeniec: F przy poddanym przeciwniku (plansza: rozbrój i puść / zwiąż / zostaw).
            player.AddComponent<Strefa.Enemies.PrisonerInteraction>().Configure(input, look, camGo.transform, pockets);
            var rope = player.AddComponent<Strefa.World.RopeInteraction>();
            rope.Configure(input, camGo.transform, pockets, motor, vitals, equipment);
            player.AddComponent<Strefa.World.AttachmentHazards>().Configure(equipment, motor, vitals, rope);
            player.AddComponent<Strefa.Debugging.ArmoryInteraction>().Configure(input, camGo.transform, pockets, equipment, player.GetComponent<BackpackHandling>(), player.GetComponentInChildren<ModularWeapon>(true));
            player.AddComponent<Strefa.Debugging.MolleBench>().Configure(input, pockets, equipment, player.GetComponent<BackpackHandling>());
            player.AddComponent<Strefa.Debugging.GunsmithBench>().Configure(input, camGo.transform, pockets, equipment, player.GetComponentInChildren<ModularWeapon>(true));
            // Hideout (F przy stole): ekran stacji, na razie czyszczenie broni.
            player.AddComponent<Strefa.World.HideoutInteraction>().Configure(input, camGo.transform, pockets, player.GetComponentInChildren<ModularWeapon>(true));
            player.AddComponent<Strefa.Debugging.MirrorView>().Configure(input, pockets, equipment, motor, handler);
            return player;
        }

        public const string HandPoseFolder = "Assets/Strefa/Settings/Body/Hands/";

        /// <summary>Pozy dłoni gracza jako assety poza Generated (tworzone z wartości z kodu, gdy ich brak), podpięte do solvera.</summary>
        public static void AssignHandPosePresets(GameObject player)
        {
            var solver = player.GetComponent<FirstPersonBodySolver>();
            if (solver == null) return;
            solver.ConfigureHandPoses(
                GetOrCreateHandPose("Right_PistolGrip", HandPose.RightGrip()),
                GetOrCreateHandPose("Left_Handguard", HandPose.LeftSupport()),
                GetOrCreateHandPose("Left_Foregrip", ForegripPose()));
        }

        /// <summary>Lewa dłoń na chwycie przednim: wszystkie palce owijają pionowy chwyt, kciuk z drugiej strony.</summary>
        public static HandPose ForegripPose() => new HandPose
        {
            Thumb = new Vector3(20f, 25f, 15f), ThumbSpread = 10f, ThumbOpposition = 35f,
            Index = new Vector3(55f, 65f, 40f), Middle = new Vector3(60f, 70f, 45f),
            Ring = new Vector3(60f, 70f, 45f), Little = new Vector3(60f, 70f, 45f),
            IndexSpread = 2f, LittleSpread = 5f,
            Wrap = new[] { true, true, true, true, true },
        };

        private static HandPosePreset GetOrCreateHandPose(string name, HandPose pose)
        {
            string path = HandPoseFolder + name + ".asset";
            var preset = UnityEditor.AssetDatabase.LoadAssetAtPath<HandPosePreset>(path);
            if (preset != null) return preset;
            System.IO.Directory.CreateDirectory(HandPoseFolder);
            preset = ScriptableObject.CreateInstance<HandPosePreset>();
            preset.Pose = pose;
            UnityEditor.AssetDatabase.CreateAsset(preset, path);
            UnityEditor.AssetDatabase.SaveAssets();
            return preset;
        }

        public const string ProportionsPresetPath = "Assets/Strefa/Settings/Body/BodyProportions_Player.asset";

        /// <summary>
        /// Wymiary gracza jako asset poza Generated: zmiany Damiana w inspektorze przeżywają przebudowę sceny.
        /// Tworzony z wartościami domyślnymi (manekin 1:1), gdy go brak.
        /// </summary>
        public static BodyProportionsPreset GetOrCreateProportionsPreset()
        {
            var preset = UnityEditor.AssetDatabase.LoadAssetAtPath<BodyProportionsPreset>(ProportionsPresetPath);
            if (preset != null) return preset;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ProportionsPresetPath));
            preset = ScriptableObject.CreateInstance<BodyProportionsPreset>();
            UnityEditor.AssetDatabase.CreateAsset(preset, ProportionsPresetPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return preset;
        }

        /// <summary>
        /// Ekwipunek gracza z zestawem startowym z katalogu i klawiszami testowymi (F6 nogi, F7 kurtka, F8 oporządzenie, F9 plecak).
        /// Bez katalogu: pusty ekwipunek.
        /// </summary>
        private static Equipment AddEquipment(GameObject player, Animator animator, ItemCatalog catalog, Material material)
        {
            var equipment = player.AddComponent<Equipment>();
            equipment.Configure(animator, catalog?.Loadout, material, catalog?.Mass);
            if (catalog == null) return equipment;
            var keys = player.AddComponent<EquipmentDebugKeys>();
            keys.Configure(equipment, new List<EquipmentDebugKeys.Group>
            {
                DebugGroup("nogi", UnityEngine.InputSystem.Key.F6, catalog.Get<WearableDefinition>("pants_cargo"), catalog.Get<WearableDefinition>("overalls")),
                DebugGroup("kurtka", UnityEngine.InputSystem.Key.F7, catalog.Get<WearableDefinition>("jacket")),
                DebugGroup("oporządzenie", UnityEngine.InputSystem.Key.F8, catalog.Get<WearableDefinition>("plate_carrier"), catalog.Get<WearableDefinition>("chest_rig")),
                DebugGroup("plecak", UnityEngine.InputSystem.Key.F9, new[] { catalog.Get<WearableDefinition>("backpack_small") }
                    .Concat(ItemCatalogBuilder.ModelBackpackIds.Select(id => catalog.Get<WearableDefinition>(id))).Where(d => d != null).ToArray()),
            });
            return equipment;
        }

        /// <summary>Głowa i szyja (klocki manekina albo obiekt głowy z modelu) widoczne tylko w cieniu.</summary>
        private static Transform[] HiddenFromCamera(Transform head, Transform neck, BodyMeshBinder.Result body)
        {
            var list = new List<Transform> { head, neck };
            if (body != null) list.AddRange(body.HiddenFromCamera);
            return list.ToArray();
        }

        private static EquipmentDebugKeys.Group DebugGroup(string name, UnityEngine.InputSystem.Key key, params WearableDefinition[] options) =>
            new EquipmentDebugKeys.Group { Name = name, Key = key, Options = new List<WearableDefinition>(options) };

        /// <summary>15 kości palców w kolejności: kciuk, wskazujący, środkowy, serdeczny, mały × (proksymalny, środkowy, dystalny).</summary>
        public static Transform[] FingerBones(GameObject player, bool right)
        {
            HumanBodyBones first = right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
            return Enumerable.Range(0, 15).Select(i => MannequinBuilder.FindBone(player, (HumanBodyBones)((int)first + i))).ToArray();
        }

        private static Transform Point(string name, Transform parent, Vector3 localPosition, Quaternion? localRotation = null)
        {
            var p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = localPosition;
            p.localRotation = localRotation ?? Quaternion.identity;
            return p;
        }
    }
}
