using System.Collections.Generic;
using System.IO;
using Strefa.Enemies;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Strefa.Editor.Building
{
    /// <summary>
    /// NavMesh i punkty osłon dla przeciwników, wypiekane przy budowie sceny: <see cref="NavMeshSurface"/> na obszarze pokoju
    /// (siatki renderowane w objętości), dane zapisane jako asset w <see cref="Folder"/>, potem osłony z krawędzi NavMesha
    /// przy przeszkodach (<see cref="BakeCover"/>).
    /// </summary>
    public static class NavigationBaker
    {
        public const string Folder = "Assets/Strefa/Generated/Navigation";

        /// <summary>Przeciwnicy i inne ruchome rzeczy nie są przeszkodami w NavMeshu.</summary>
        public static void Exclude(GameObject go)
        {
            var modifier = go.GetComponent<NavMeshModifier>();
            if (modifier == null) modifier = go.AddComponent<NavMeshModifier>();
            modifier.ignoreFromBuild = true;
            modifier.applyToChildren = true;
        }

        /// <summary>
        /// NavMesh w objętości <paramref name="center"/> / <paramref name="size"/> (układ <paramref name="root"/>), zapisany jako asset
        /// w <paramref name="folder"/> (domyślnie <see cref="Folder"/>). <paramref name="geometry"/>: siatki renderowane (pokoje greybox)
        /// albo kolidery (teren: TerrainCollider z kolizją drzew, budynki z MeshCollider; woda bez kolidera zostaje poza NavMeshem).
        /// </summary>
        public static NavMeshSurface Bake(Transform root, Vector3 center, Vector3 size, string name,
            NavMeshCollectGeometry geometry = NavMeshCollectGeometry.RenderMeshes, string folder = null)
        {
            folder = folder ?? Folder;
            Physics.SyncTransforms();
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = center;
            surface.size = size;
            surface.useGeometry = geometry;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
            {
                Debug.LogWarning($"[Strefa] NavMesh „{name}” się nie wypiekł.");
                return surface;
            }
            Directory.CreateDirectory(folder);
            string path = $"{folder}/{name}_NavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            return surface;
        }

        /// <summary>
        /// Osłony: siatka punktów co <paramref name="step"/> m w obszarze (świat), rzut na NavMesh, najbliższa krawędź; gdy krawędź
        /// jest blisko, a za nią promień na wysokości 0,5 m trafia przeszkodę, punkt jest osłoną (wysoką, gdy przeszkoda zasłania
        /// też na 1,5 m). Punkty bliżej siebie niż <paramref name="spacing"/> m są łączone. Przeciwnicy nie są przeszkodami.
        /// <paramref name="groundHeight"/> (świat x, z → wysokość ziemi): na nierównym terenie próbka NavMesha idzie od ziemi w danym punkcie,
        /// a nie od spodu obszaru.
        /// </summary>
        public static List<CoverPoint> BakeCover(Vector3 worldCenter, Vector3 size, float step = 0.6f, float spacing = 1.1f,
            System.Func<float, float, float> groundHeight = null)
        {
            Physics.SyncTransforms();
            var points = new List<CoverPoint>();
            float y = worldCenter.y - size.y / 2f + 0.5f;
            for (float x = worldCenter.x - size.x / 2f; x <= worldCenter.x + size.x / 2f; x += step)
            for (float z = worldCenter.z - size.z / 2f; z <= worldCenter.z + size.z / 2f; z += step)
            {
                float sampleY = groundHeight != null ? groundHeight(x, z) + 0.5f : y;
                if (!NavMesh.SamplePosition(new Vector3(x, sampleY, z), out var onMesh, 0.6f, NavMesh.AllAreas)) continue;
                if (!NavMesh.FindClosestEdge(onMesh.position, out var edge, NavMesh.AllAreas) || edge.distance > 0.45f) continue;
                Vector3 dir = edge.position - onMesh.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-4f) { dir = -edge.normal; dir.y = 0f; }
                if (dir.sqrMagnitude < 1e-4f) continue;
                dir.Normalize();
                float reach = edge.distance + 0.9f;
                if (!Obstacle(onMesh.position + Vector3.up * 0.5f, dir, reach)) continue;
                bool high = Obstacle(onMesh.position + Vector3.up * 1.5f, dir, reach);
                bool near = false;
                foreach (var p in points) if ((p.Position - onMesh.position).sqrMagnitude < spacing * spacing) { near = true; break; }
                if (!near) points.Add(new CoverPoint(onMesh.position, dir, high));
            }
            return points;
        }

        private static bool Obstacle(Vector3 from, Vector3 dir, float distance)
        {
            foreach (var hit in Physics.RaycastAll(from, dir, distance, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<EnemyBody>() == null) return true;
            return false;
        }
    }
}
