using System.Collections.Generic;
using Strefa.Editor.Inventory;
using Strefa.Editor.WeaponParts;
using Strefa.Enemies;
using Strefa.Inventory;
using Strefa.Vitals;
using UnityEngine;
using UnityEngine.AI;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// Manekin przeciwnika: to samo ciało i szkielet co gracz (<see cref="MannequinBuilder"/> + mesh MPFB przez <see cref="BodyMeshBinder"/>),
    /// Animator z Avatarem Humanoid, ekwipunek z zestawu (<see cref="Equipment"/>, bez linii F3) i ragdoll składany kodem
    /// (zamiast kreatora Unity): segmenty z colliderami (one są też strefami trafień, <see cref="HitSegment"/>),
    /// ciała i stawy jak w kreatorze ragdolla. Stoi w stałej pozie (ręce opuszczone), bez animacji.
    /// </summary>
    public static class EnemyBuilder
    {
        /// <summary>Opuszczenie ramion w pozie stojącej (° od T-pozy).</summary>
        public const float StandingArmDrop = 75f;

        private enum Shape { Box, Sphere, Capsule }

        /// <summary>Segment ciała: kość, collider (w układzie kości, T-poza), część ciała i strefa pancerza, ciało i staw ragdolla.</summary>
        private sealed class Segment
        {
            public HumanBodyBones Bone;
            public BodyPart Part;
            public BodyZone Zone;
            public Shape Shape;
            public Vector3 Center, Size; // Box: rozmiar; Sphere: x = promień; Capsule: x = promień, y = wysokość, z = oś (0 X, 1 Y, 2 Z)
            public float Mass; // 0 = bez własnego ciała (collider należy do ciała rodzica)
            public HumanBodyBones? JointTo;
            public Vector3 Twist, Swing;
            public float LowTwist, HighTwist, Swing1, Swing2;
            public CriticalKind WholeCritical;
            public CriticalSphere[] Critical = new CriticalSphere[0];
        }

        private static List<Segment> Segments()
        {
            var right = Vector3.right; var up = Vector3.up; var forward = Vector3.forward;
            var list = new List<Segment>
            {
                new Segment { Bone = HumanBodyBones.Hips, Part = BodyPart.Torso, Zone = BodyZone.Hips, Shape = Shape.Box,
                    Center = new Vector3(0f, 0.05f, 0f), Size = new Vector3(0.32f, 0.22f, 0.21f), Mass = 12f },
                new Segment { Bone = HumanBodyBones.Spine, Part = BodyPart.Torso, Zone = BodyZone.Abdomen, Shape = Shape.Box,
                    Center = new Vector3(0f, 0.075f, 0f), Size = new Vector3(0.28f, 0.16f, 0.19f) },
                // Klatka z górną klatką w jednym ciele; w środku serce (zabija) i płuca (krwotok).
                new Segment { Bone = HumanBodyBones.Chest, Part = BodyPart.Torso, Zone = BodyZone.Chest, Shape = Shape.Box,
                    Center = new Vector3(0f, 0.15f, 0f), Size = new Vector3(0.34f, 0.32f, 0.23f), Mass = 20f,
                    JointTo = HumanBodyBones.Hips, Twist = right, Swing = forward, LowTwist = -20f, HighTwist = 20f, Swing1 = 10f, Swing2 = 10f,
                    Critical = new[]
                    {
                        new CriticalSphere(CriticalKind.Heart, new Vector3(-0.03f, 0.12f, 0.03f), 0.05f),
                        new CriticalSphere(CriticalKind.Lung, new Vector3(-0.08f, 0.16f, 0f), 0.065f),
                        new CriticalSphere(CriticalKind.Lung, new Vector3(0.08f, 0.16f, 0f), 0.065f),
                    } },
                // Szyja: cała krytyczna (krwotok), collider w ciele klatki.
                new Segment { Bone = HumanBodyBones.Neck, Part = BodyPart.Head, Zone = BodyZone.Neck, Shape = Shape.Capsule,
                    Center = new Vector3(0f, 0.05f, 0.016f), Size = new Vector3(0.055f, 0.14f, 1f), WholeCritical = CriticalKind.Neck },
                new Segment { Bone = HumanBodyBones.Head, Part = BodyPart.Head, Zone = BodyZone.Head, Shape = Shape.Sphere,
                    Center = new Vector3(0f, 0.085f, 0.01f), Size = new Vector3(0.105f, 0f, 0f), Mass = 5f,
                    JointTo = HumanBodyBones.Chest, Twist = right, Swing = forward, LowTwist = -40f, HighTwist = 25f, Swing1 = 25f, Swing2 = 25f,
                    Critical = new[] { new CriticalSphere(CriticalKind.Brain, new Vector3(0f, 0.10f, 0f), 0.065f) } },
            };
            foreach (float s in new[] { -1f, 1f })
            {
                bool left = s < 0f;
                list.Add(new Segment { Bone = left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                    Part = left ? BodyPart.LeftArm : BodyPart.RightArm, Zone = left ? BodyZone.LeftArm : BodyZone.RightArm, Shape = Shape.Capsule,
                    Center = new Vector3(0.15f * s, 0f, 0f), Size = new Vector3(0.05f, 0.40f, 0f), Mass = 2.5f,
                    JointTo = HumanBodyBones.Chest, Twist = up * s * -1f, Swing = forward, LowTwist = -70f, HighTwist = 10f, Swing1 = 50f, Swing2 = 50f });
                list.Add(new Segment { Bone = left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                    Part = left ? BodyPart.LeftArm : BodyPart.RightArm, Zone = left ? BodyZone.LeftArm : BodyZone.RightArm, Shape = Shape.Capsule,
                    Center = new Vector3(0.18f * s, 0f, 0f), Size = new Vector3(0.045f, 0.44f, 0f), Mass = 1.5f,
                    JointTo = left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, Twist = forward * s * -1f, Swing = up,
                    LowTwist = -90f, HighTwist = 0f, Swing1 = 0f, Swing2 = 0f });
                list.Add(new Segment { Bone = left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg,
                    Part = left ? BodyPart.LeftLeg : BodyPart.RightLeg, Zone = left ? BodyZone.LeftThigh : BodyZone.RightThigh, Shape = Shape.Capsule,
                    Center = new Vector3(0f, -0.225f, 0f), Size = new Vector3(0.075f, 0.55f, 1f), Mass = 8f,
                    JointTo = HumanBodyBones.Hips, Twist = right, Swing = forward, LowTwist = -20f, HighTwist = 70f, Swing1 = 30f, Swing2 = 30f });
                list.Add(new Segment { Bone = left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg,
                    Part = left ? BodyPart.LeftLeg : BodyPart.RightLeg, Zone = left ? BodyZone.LeftShin : BodyZone.RightShin, Shape = Shape.Capsule,
                    Center = new Vector3(0f, -0.25f, 0.02f), Size = new Vector3(0.055f, 0.56f, 1f), Mass = 4f,
                    JointTo = left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg, Twist = right, Swing = forward,
                    LowTwist = -80f, HighTwist = 0f, Swing1 = 0f, Swing2 = 0f });
            }
            return list;
        }

        /// <param name="avatar">Wspólny Avatar manekina (jak gracza); null: budowany z tego szkieletu.</param>
        public static EnemyBody Build(string name, string displayName, LoadoutDefinition loadout, ItemCatalog catalog, WoundCatalog wounds,
            Material bodyMaterial, Material gearMaterial, Avatar avatar)
        {
            var bodyModel = BodyMeshBinder.LoadBaseBody();
            var enemy = MannequinBuilder.Build(name, bodyMaterial, boxes: bodyModel == null);
            if (bodyModel != null) BodyMeshBinder.Attach(enemy, bodyModel, bodyMaterial, saveAssets: true);
            MannequinBuilder.AddSleeveRoots(enemy); // w T-pozie; okrycia z rękawami mają wagi na kościach rękawu
            var animator = enemy.AddComponent<Animator>();
            animator.avatar = avatar != null ? avatar : MannequinBuilder.BuildAvatar(enemy);
            animator.applyRootMotion = false;

            Transform Bone(HumanBodyBones b) => MannequinBuilder.FindBone(enemy, b);

            // Ragdoll w T-pozie (osie stawów jak w kreatorze ragdolla), dopiero potem poza stojąca.
            var bodies = BuildRagdoll(enemy);
            Bone(HumanBodyBones.LeftUpperArm).localRotation = Quaternion.Euler(0f, 0f, StandingArmDrop);
            Bone(HumanBodyBones.RightUpperArm).localRotation = Quaternion.Euler(0f, 0f, -StandingArmDrop);

            var equipment = enemy.AddComponent<Equipment>();
            equipment.Configure(animator, loadout, gearMaterial, catalog?.Mass, showDebugLines: false);

            var body = enemy.AddComponent<EnemyBody>();
            body.DisplayName = displayName;
            body.Configure(animator, equipment, wounds, catalog?.BallisticProtection, Bone(HumanBodyBones.Hips), Bone(HumanBodyBones.Head),
                Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.RightUpperArm), bodies);
            return body;
        }

        /// <summary>
        /// Żołnierz z manekina (etap 2): NavMeshAgent, model broni z arsenału (<paramref name="weaponKey"/>, bez danych: klocek)
        /// z wylotem przy barku, <see cref="EnemySoldier"/> z profilem i osłonami. Przeciwnik nie jest przeszkodą w NavMeshu.
        /// </summary>
        public static EnemySoldier AddSoldier(EnemyBody body, SoldierProfile profile, CoverSet cover, string weaponKey, Material weaponMaterial)
        {
            var go = body.gameObject;
            Transform Bone(HumanBodyBones b) => MannequinBuilder.FindBone(go, b);

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = profile != null ? profile.WalkSpeed : 1.4f;
            agent.angularSpeed = 240f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.2f;
            NavigationBaker.Exclude(go);

            var pivot = new GameObject("WeaponPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0.14f, 1.42f, 0.12f);
            var muzzle = BuildWeaponModel(weaponKey, pivot, weaponMaterial, out string caliber, out int capacity);

            var soldier = go.AddComponent<EnemySoldier>();
            soldier.Configure(body, agent, profile, cover, pivot, muzzle, caliber, capacity, Bone(HumanBodyBones.Hips),
                Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.RightLowerLeg));
            return soldier;
        }

        /// <summary>Model broni z części arsenału (stopka kolby w punkcie obrotu, oś lufy wzdłuż +Z). Zwraca wylot.</summary>
        private static Transform BuildWeaponModel(string key, Transform pivot, Material material, out string caliber, out int capacity)
        {
            var data = WeaponArsenalCatalog.Load().weapons.Find(w => w.key == key);
            var model = new GameObject($"Weapon_{key}").transform;
            model.SetParent(pivot, false);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(model, false);
            caliber = data != null && !string.IsNullOrEmpty(data.caliber) ? data.caliber : "Ammo.556x45";
            capacity = data != null && data.capacity > 0 ? data.capacity : 30;
            if (data == null)
            {
                GreyboxFactory.VisualBox("Greybox", model, new Vector3(0f, 0f, 0.4f), new Vector3(0.06f, 0.12f, 0.9f), Quaternion.identity, material);
                muzzle.localPosition = new Vector3(0f, 0.02f, 0.86f);
                return muzzle;
            }
            foreach (var part in data.parts) AddMesh(model, part.id, WeaponArsenalCatalog.LoadMesh(key, part.id), Vector3.zero, material);
            if (data.HasMagazine) AddMesh(model, data.magazine.mesh, WeaponArsenalCatalog.LoadMesh(key, data.magazine.mesh), V(data.magazine.anchor), material);
            model.localPosition = data.anchors != null ? -V(data.anchors.butt) : Vector3.zero;
            muzzle.localPosition = data.anchors != null ? V(data.anchors.muzzle) : new Vector3(0f, 0f, data.length);
            return muzzle;
        }

        private static void AddMesh(Transform parent, string name, Mesh mesh, Vector3 position, Material material)
        {
            if (mesh == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        /// <summary>Collidery segmentów z <see cref="HitSegment"/>, kinematyczne ciała i stawy CharacterJoint (wyłączone do śmierci).</summary>
        private static Rigidbody[] BuildRagdoll(GameObject enemy)
        {
            var segments = Segments();
            var byBone = new Dictionary<HumanBodyBones, Rigidbody>();
            foreach (var s in segments)
            {
                var bone = MannequinBuilder.FindBone(enemy, s.Bone);
                if (bone == null) { Debug.LogWarning($"[Strefa] {enemy.name}: brak kości {s.Bone} dla ragdolla."); continue; }
                AddCollider(bone.gameObject, s);
                var hit = bone.gameObject.AddComponent<HitSegment>();
                hit.Part = s.Part;
                hit.Zone = s.Zone;
                hit.WholeCritical = s.WholeCritical;
                hit.Critical = new List<CriticalSphere>(s.Critical);
                if (s.Mass <= 0f) continue;
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = s.Mass;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                byBone[s.Bone] = rb;
            }
            foreach (var s in segments)
            {
                if (s.Mass <= 0f || !s.JointTo.HasValue || !byBone.TryGetValue(s.Bone, out var rb) || !byBone.TryGetValue(s.JointTo.Value, out var parent)) continue;
                var joint = rb.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.anchor = Vector3.zero;
                joint.axis = rb.transform.InverseTransformDirection(s.Twist);
                joint.swingAxis = rb.transform.InverseTransformDirection(s.Swing);
                joint.enableProjection = true;
                var low = joint.lowTwistLimit; low.limit = s.LowTwist; joint.lowTwistLimit = low;
                var high = joint.highTwistLimit; high.limit = s.HighTwist; joint.highTwistLimit = high;
                var swing1 = joint.swing1Limit; swing1.limit = s.Swing1; joint.swing1Limit = swing1;
                var swing2 = joint.swing2Limit; swing2.limit = s.Swing2; joint.swing2Limit = swing2;
            }
            return new List<Rigidbody>(byBone.Values).ToArray();
        }

        private static void AddCollider(GameObject go, Segment s)
        {
            switch (s.Shape)
            {
                case Shape.Box:
                    var box = go.AddComponent<BoxCollider>();
                    box.center = s.Center;
                    box.size = s.Size;
                    break;
                case Shape.Sphere:
                    var sphere = go.AddComponent<SphereCollider>();
                    sphere.center = s.Center;
                    sphere.radius = s.Size.x;
                    break;
                default:
                    var capsule = go.AddComponent<CapsuleCollider>();
                    capsule.center = s.Center;
                    capsule.radius = s.Size.x;
                    capsule.height = s.Size.y;
                    capsule.direction = Mathf.Abs(s.Center.x) > Mathf.Abs(s.Center.y) ? 0 : 1;
                    break;
            }
        }
    }
}
