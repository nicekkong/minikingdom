using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniKingdom.EditorTools
{
    /// <summary>여러 모델을 메시 하나로 합쳐 파일로 저장한다. 그리기 횟수를 줄이기 위한 도구다.</summary>
    public static class MeshBaker
    {
        /// <summary>root 아래의 모든 메시를 root 기준 좌표로 합친다. 재질마다 서브메시가 하나씩 생긴다.</summary>
        public static Mesh Combine(string path, GameObject root, out Material[] materials, int maxTriangles = int.MaxValue)
        {
            var groups = new List<(Material material, List<CombineInstance> parts)>();
            var temporary = new List<Mesh>();
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh, true);
                    temporary.Add(mesh);
                }
                else mesh = renderer.GetComponent<MeshFilter>().sharedMesh;

                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material material = renderer.sharedMaterials[s];
                    int g = groups.FindIndex(x => x.material == material);
                    if (g < 0)
                    {
                        g = groups.Count;
                        groups.Add((material, new List<CombineInstance>()));
                    }
                    groups[g].parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = toRoot * renderer.localToWorldMatrix });
                }
            }

            var layers = new List<CombineInstance>();
            foreach (var group in groups)
            {
                var layer = new Mesh { indexFormat = IndexFormat.UInt32 };
                layer.CombineMeshes(group.parts.ToArray(), true, true);
                temporary.Add(layer);
                layers.Add(new CombineInstance { mesh = layer });
            }
            var result = new Mesh();
            result.CombineMeshes(layers.ToArray(), false, false);
            foreach (Mesh mesh in temporary) Object.DestroyImmediate(mesh);

            KeepPositionNormalUv(result);
            materials = groups.Select(g => g.material).ToArray();
            return Save(path, maxTriangles < int.MaxValue ? Simplify(result, maxTriangles) : result);
        }

        /// <summary>
        /// 한 뼈대를 나눠 쓰는 여러 메시(와 뼈에 매단 물건)를 피부 메시 하나로 합친다.
        /// keep은 부위마다 남길 삼각형의 비율이다. 부위별로 줄여야 가는 팔뼈가 사라지지 않는다.
        /// 재질은 하나로 본다. 돌려주는 bones는 실제로 쓰는 뼈만 담는다.
        /// </summary>
        public static Mesh CombineSkinned(string path, GameObject root, Func<string, float> keep, out Transform[] bones)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();
            var used = new List<Transform>();
            var temporary = new List<Mesh>();
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix;

            int BoneIndex(Transform bone)
            {
                int i = used.IndexOf(bone);
                if (i >= 0) return i;
                used.Add(bone);
                return used.Count - 1;
            }

            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                var skinned = renderer as SkinnedMeshRenderer;
                Mesh source = skinned != null ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                Mesh mesh = Simplify(Object.Instantiate(source), Mathf.CeilToInt(source.triangles.Length / 3 * keep(renderer.name)));
                temporary.Add(mesh);
                Vector3[] v = mesh.vertices, n = mesh.normals;
                int first = vertices.Count;
                uvs.AddRange(mesh.uv);
                foreach (int t in mesh.triangles) triangles.Add(first + t);
                if (skinned == null)
                {
                    Matrix4x4 m = toRoot * renderer.localToWorldMatrix;
                    int bone = BoneIndex(renderer.transform.parent);
                    for (int i = 0; i < v.Length; i++)
                    {
                        vertices.Add(m.MultiplyPoint3x4(v[i]));
                        normals.Add(m.MultiplyVector(n[i]).normalized);
                        weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                    }
                    continue;
                }

                Matrix4x4[] bind = mesh.bindposes;
                Transform[] from = skinned.bones;
                BoneWeight[] w = mesh.boneWeights;
                for (int i = 0; i < v.Length; i++)
                {
                    BoneWeight b = w[i];
                    Matrix4x4 m = toRoot * from[b.boneIndex0].localToWorldMatrix * bind[b.boneIndex0]; // 기본 자세에서는 모든 뼈가 같은 값이다
                    vertices.Add(m.MultiplyPoint3x4(v[i]));
                    normals.Add(m.MultiplyVector(n[i]).normalized);
                    if (b.weight0 > 0f) b.boneIndex0 = BoneIndex(from[b.boneIndex0]);
                    b.boneIndex1 = b.weight1 > 0f ? BoneIndex(from[b.boneIndex1]) : 0;
                    b.boneIndex2 = b.weight2 > 0f ? BoneIndex(from[b.boneIndex2]) : 0;
                    b.boneIndex3 = b.weight3 > 0f ? BoneIndex(from[b.boneIndex3]) : 0;
                    weights.Add(b);
                }
            }

            var result = new Mesh();
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetUVs(0, uvs);
            result.boneWeights = weights.ToArray();
            result.bindposes = used.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
            result.SetTriangles(triangles, 0);
            bones = used.ToArray();
            result.RecalculateBounds();
            foreach (Mesh mesh in temporary) Object.DestroyImmediate(mesh);
            return Save(path, result);
        }

        /// <summary>삼각형이 maxTriangles 이하가 되도록 단순하게 만든 메시. Unity의 Mesh LOD 생성기를 쓴다.</summary>
        public static Mesh Simplify(Mesh mesh, int maxTriangles)
        {
            MeshLodUtility.GenerateMeshLods(mesh, -1);
            int lod = 0;
            while (lod + 1 < mesh.lodCount && TriangleCount(mesh, lod) > maxTriangles) lod++;

            // 남은 삼각형이 쓰는 꼭짓점만 옮긴다.
            var map = new Dictionary<int, int>();
            var keep = new List<int>();
            var layers = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] indices = mesh.GetIndices(s, lod, true);
                for (int i = 0; i < indices.Length; i++)
                {
                    if (!map.TryGetValue(indices[i], out int to))
                    {
                        to = keep.Count;
                        map.Add(indices[i], to);
                        keep.Add(indices[i]);
                    }
                    indices[i] = to;
                }
                layers.Add(indices);
            }

            Vector3[] v = mesh.vertices, n = mesh.normals;
            Vector2[] uv = mesh.uv;
            BoneWeight[] w = mesh.boneWeights;
            var result = new Mesh();
            result.SetVertices(keep.Select(i => v[i]).ToList());
            result.SetNormals(keep.Select(i => n[i]).ToList());
            result.SetUVs(0, keep.Select(i => uv[i]).ToList());
            if (w.Length > 0)
            {
                result.boneWeights = keep.Select(i => w[i]).ToArray();
                result.bindposes = mesh.bindposes;
            }
            result.subMeshCount = layers.Count;
            for (int s = 0; s < layers.Count; s++) result.SetTriangles(layers[s], s);
            result.RecalculateBounds();
            Object.DestroyImmediate(mesh);
            return result;
        }

        static int TriangleCount(Mesh mesh, int lod)
        {
            int count = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) count += mesh.GetIndices(s, lod, true).Length / 3;
            return count;
        }

        /// <summary>메시 파일을 만들거나, 이미 있으면 참조가 끊기지 않게 내용만 바꾼다.</summary>
        public static Mesh Save(string path, Mesh mesh)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            mesh.name = Path.GetFileNameWithoutExtension(path);
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        /// <summary>모델이 쓰는 색표 위치를 바꾼다. 원본은 그대로 두고 복사본을 쓴다. 돌려준 복사본은 다 구운 뒤 Discard로 지운다.</summary>
        public static List<Mesh> Recolor(GameObject model, Func<Vector2, Vector2> change)
        {
            var copies = new List<Mesh>();
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                var skinned = renderer as SkinnedMeshRenderer;
                var filter = renderer.GetComponent<MeshFilter>();
                Mesh copy = Object.Instantiate(skinned != null ? skinned.sharedMesh : filter.sharedMesh);
                copy.uv = copy.uv.Select(change).ToArray();
                copies.Add(copy);
                if (skinned != null) skinned.sharedMesh = copy;
                else filter.sharedMesh = copy;
            }
            return copies;
        }

        public static void Discard(List<Mesh> copies)
        {
            foreach (Mesh copy in copies) Object.DestroyImmediate(copy);
            copies.Clear();
        }

        // 재질이 쓰지 않는 자료(탄젠트, 둘째 UV, 색)를 버려 메모리를 줄인다.
        static void KeepPositionNormalUv(Mesh mesh)
        {
            mesh.tangents = null;
            mesh.colors = null;
            mesh.uv2 = null;
            mesh.uv3 = null;
            mesh.uv4 = null;
            mesh.RecalculateBounds();
        }
    }
}
