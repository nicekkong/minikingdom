using System.Collections.Generic;
using System.Linq;
using MiniKingdom.Core;
using MiniKingdom.Game;
using UnityEditor;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>지도 판의 테두리, 길, 탁자처럼 코드로 만드는 모양.</summary>
    public static class BoardGeometry
    {
        const float HexRadius = 1.1547f;

        // ---- 육각 타일 판의 윤곽 ----

        /// <summary>타일 묶음의 바깥 윤곽을 시계 반대 방향 점 목록으로 돌려준다.</summary>
        public static List<Vector2> Outline(IReadOnlyList<Vector2> tileCentres)
        {
            var edges = new HashSet<(Vector2Int from, Vector2Int to)>();
            var position = new Dictionary<Vector2Int, Vector2>();
            foreach (Vector2 centre in tileCentres)
            {
                for (int k = 0; k < 6; k++)
                {
                    Vector2 a = Corner(centre, k), b = Corner(centre, k + 1);
                    position[Key(a)] = a;
                    position[Key(b)] = b;
                    edges.Add((Key(a), Key(b)));
                }
            }
            // 이웃 타일은 같은 변을 반대 방향으로 지난다. 짝이 없는 변만 바깥 윤곽이다.
            var next = new Dictionary<Vector2Int, Vector2Int>();
            foreach (var edge in edges)
                if (!edges.Contains((edge.to, edge.from))) next[edge.from] = edge.to;

            var outline = new List<Vector2>();
            Vector2Int start = next.Keys.OrderBy(k => k.x).ThenBy(k => k.y).First();
            for (Vector2Int at = start; outline.Count == 0 || at != start; at = next[at]) outline.Add(position[at]);
            return outline;
        }

        static Vector2 Corner(Vector2 centre, int k)
        {
            float angle = (90f + 60f * k) * Mathf.Deg2Rad;
            return centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * HexRadius;
        }

        static Vector2Int Key(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x * 50f), Mathf.RoundToInt(p.y * 50f));

        static Vector2[] Offset(IReadOnlyList<Vector2> loop, float distance)
        {
            var result = new Vector2[loop.Count];
            for (int i = 0; i < loop.Count; i++)
            {
                Vector2 n0 = OutwardNormal(loop[(i + loop.Count - 1) % loop.Count], loop[i]);
                Vector2 n1 = OutwardNormal(loop[i], loop[(i + 1) % loop.Count]);
                Vector2 mitre = (n0 + n1).normalized;
                result[i] = loop[i] + mitre * (distance / Vector2.Dot(mitre, n1));
            }
            return result;
        }

        static Vector2 OutwardNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = (b - a).normalized;
            return new Vector2(d.y, -d.x);
        }

        /// <summary>윤곽을 따라 단면(바깥 거리, 높이)을 돌린 띠. 면마다 각이 서는 나무 조각 느낌이다.</summary>
        public static Mesh Frame(string name, IReadOnlyList<Vector2> outline, Vector2[] profile, float uvScale)
        {
            var b = new MeshBuffer();
            for (int p = 0; p + 1 < profile.Length; p++)
            {
                Vector2[] inner = Offset(outline, profile[p].x), outer = Offset(outline, profile[p + 1].x);
                // 나뭇결이 둘레를 따라 흐르고 판자 하나 폭을 벗어나지 않게 한다.
                float v0 = (p + 0.2f) / (profile.Length * GeneratedTextures.WoodPlanks);
                float v1 = (p + 0.95f) / (profile.Length * GeneratedTextures.WoodPlanks);
                for (int i = 0; i < outline.Count; i++)
                {
                    int j = (i + 1) % outline.Count;
                    float u = i * 0.37f;
                    float length = Vector2.Distance(outer[i], outer[j]) * uvScale;
                    b.Quad(At(inner[i], profile[p].y), At(inner[j], profile[p].y), At(outer[j], profile[p + 1].y), At(outer[i], profile[p + 1].y),
                        new Vector2(u, v0), new Vector2(u + length, v0), new Vector2(u + length, v1), new Vector2(u, v1));
                }
            }
            return b.Save(name);
        }

        /// <summary>윤곽 바깥으로 퍼지는 띠. 세로 UV가 0(안쪽)에서 1(바깥쪽)로 간다.</summary>
        public static Mesh Skirt(string name, IReadOnlyList<Vector2> outline, float from, float to, float height)
        {
            var b = new MeshBuffer();
            Vector2[] inner = Offset(outline, from), outer = Offset(outline, to);
            for (int i = 0; i < outline.Count; i++)
            {
                int j = (i + 1) % outline.Count;
                b.Quad(At(inner[i], height), At(inner[j], height), At(outer[j], height), At(outer[i], height),
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            }
            return b.Save(name);
        }

        static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        // ---- 길 ----

        /// <summary>
        /// 길을 따라가는 띠. 꺾은선의 각을 앞뒤 smoothing만큼 평균 내어 부드럽게 다듬고 앞뒤를 조금 늘린다.
        /// 굽이가 좁은 길일수록 평균이 안쪽으로 당겨지므로 smoothing을 줄인다.
        /// </summary>
        public static Mesh Road(string name, MapPath path, float halfWidth, float extendStart, float extendEnd, float height, float uvLength, float smoothing = 0.28f)
        {
            const float step = 0.08f;
            int count = Mathf.CeilToInt((path.Length + extendStart + extendEnd) / step);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= count; i++)
            {
                float d = Mathf.Lerp(-extendStart, path.Length + extendEnd, i / (float)count);
                Vector2 centre = Vector2.zero, ahead = Vector2.zero, behind = Vector2.zero;
                const int samples = 4;
                for (int s = -samples; s <= samples; s++)
                {
                    float o = smoothing * s / samples;
                    centre += Extended(path, d + o) / (2 * samples + 1);
                    ahead += Extended(path, d + o + 0.1f);
                    behind += Extended(path, d + o - 0.1f);
                }
                Vector2 tangent = (ahead - behind).normalized;
                var left = new Vector2(-tangent.y, tangent.x);
                vertices.Add(At(centre + left * halfWidth, height));
                vertices.Add(At(centre - left * halfWidth, height));
                uvs.Add(new Vector2(d / uvLength, 1f));
                uvs.Add(new Vector2(d / uvLength, 0f));
                if (i == 0) continue;
                int v = i * 2;
                triangles.AddRange(new[] { v - 2, v, v - 1, v, v + 1, v - 1 });
            }
            return Store(name, vertices, uvs, triangles);
        }

        /// <summary>
        /// 여러 줄기를 한 메시에 담는 띠. 길과 달리 끝을 늘리거나 동굴 쪽으로 굽히지 않는다.
        /// 세로 UV는 왼쪽 가장자리 1, 오른쪽 0이고 가로 UV는 줄기를 따라 간 거리다.
        /// </summary>
        public static Mesh Ribbons(string name, IEnumerable<MapPath> paths, float halfWidth, float height, float uvLength)
        {
            const float step = 0.08f;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float offset = 0f; // 줄기마다 무늬가 같지 않게 UV를 민다
            foreach (MapPath path in paths)
            {
                int count = Mathf.CeilToInt(path.Length / step), first = vertices.Count;
                for (int i = 0; i <= count; i++)
                {
                    float d = path.Length * i / count;
                    Vec2 p = path.PointAt(d), t = path.DirectionAt(Mathf.Clamp(d, 0.05f, path.Length - 0.05f));
                    var centre = new Vector2(p.X, p.Y);
                    var left = new Vector2(-t.Y, t.X);
                    vertices.Add(At(centre + left * halfWidth, height));
                    vertices.Add(At(centre - left * halfWidth, height));
                    uvs.Add(new Vector2((d + offset) / uvLength, 1f));
                    uvs.Add(new Vector2((d + offset) / uvLength, 0f));
                    if (i == 0) continue;
                    int v = first + i * 2;
                    triangles.AddRange(new[] { v - 2, v, v - 1, v, v + 1, v - 1 });
                }
                offset += 0.37f * uvLength;
            }
            return Store(name, vertices, uvs, triangles);
        }

        static Vector2 Extended(MapPath path, float d)
        {
            Vector3 p = RoadShape.PointAt(path, d);
            return new Vector2(p.x, p.z);
        }

        // ---- 탁자 ----

        public static Mesh Table(string name, float halfSize, float uvSize)
        {
            var b = new MeshBuffer();
            float h = halfSize, t = halfSize / uvSize;
            b.Quad(new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h),
                new Vector2(-t, -t), new Vector2(-t, t), new Vector2(t, t), new Vector2(t, -t));
            return b.Save(name);
        }

        // ---- 주사위 ----

        /// <summary>한 변이 1인, 모서리를 깎은 주사위. 눈은 얇은 원판이다.</summary>
        public static Mesh Die(string name, Vector2 bodyUv, Vector2 pipUv)
        {
            const float half = 0.5f, flat = 0.40f, pip = 0.085f, spread = 0.22f;
            var b = new MeshBuffer();
            // 마주 보는 면의 합은 7이다.
            var faces = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            var values = new[] { 6, 1, 5, 2, 4, 3 };
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = faces[f];
                Vector3 s = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 t = Vector3.Cross(n, s);
                b.Outward(bodyUv, n * half + (s + t) * flat, n * half + (s - t) * flat, n * half - (s + t) * flat, n * half + (t - s) * flat);
                foreach (Vector2 p in Pips(values[f]))
                {
                    Vector3 centre = n * (half + 0.004f) + (s * p.x + t * p.y) * spread;
                    for (int i = 0; i < 12; i++)
                    {
                        float a0 = i * Mathf.PI / 6f, a1 = a0 + Mathf.PI / 6f;
                        b.Outward(pipUv, centre, centre + (s * Mathf.Cos(a0) + t * Mathf.Sin(a0)) * pip, centre + (s * Mathf.Cos(a1) + t * Mathf.Sin(a1)) * pip);
                    }
                }
            }
            // 깎인 모서리 12개와 꼭짓점 8개
            for (int i = 0; i < 6; i++)
            for (int j = i + 1; j < 6; j++)
            {
                Vector3 m = faces[i], n = faces[j];
                if (Vector3.Dot(m, n) != 0f) continue;
                Vector3 along = Vector3.Cross(m, n) * flat;
                b.Outward(bodyUv, m * half + n * flat + along, m * flat + n * half + along, m * flat + n * half - along, m * half + n * flat - along);
            }
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                b.Outward(bodyUv, new Vector3(x * half, y * flat, z * flat), new Vector3(x * flat, y * half, z * flat), new Vector3(x * flat, y * flat, z * half));
            return b.Save(name);
        }

        static IEnumerable<Vector2> Pips(int value)
        {
            if (value % 2 == 1) yield return Vector2.zero;
            if (value >= 2) { yield return new Vector2(1, 1); yield return new Vector2(-1, -1); }
            if (value >= 4) { yield return new Vector2(1, -1); yield return new Vector2(-1, 1); }
            if (value == 6) { yield return new Vector2(0, 1); yield return new Vector2(0, -1); }
        }

        // ---- 돌려 깎은 모양(불꽃, 뼈, 받침) ----

        /// <summary>단면의 한 층. Shift는 층 전체를 x 방향으로 민 거리, Uv는 이 층의 색표 위치다.</summary>
        public readonly struct Ring
        {
            public readonly float Height, Radius, Shift;
            public readonly Vector2 Uv;

            public Ring(float height, float radius, Vector2 uv, float shift = 0f)
            {
                Height = height;
                Radius = radius;
                Uv = uv;
                Shift = shift;
            }
        }

        /// <summary>층을 아래에서 위로 이은 각진 모양. twist는 층마다 어긋나는 정도(한 면 기준).</summary>
        public static void Lathe(MeshBuffer b, IReadOnlyList<Ring> rings, int sides, float twist = 0f)
        {
            for (int r = 0; r + 1 < rings.Count; r++)
            for (int i = 0; i < sides; i++)
            {
                Ring low = rings[r], high = rings[r + 1];
                b.Quad(Point(low, i, r), Point(high, i, r + 1), Point(high, i + 1, r + 1), Point(low, i + 1, r), low.Uv, high.Uv, high.Uv, low.Uv);
            }

            Vector3 Point(Ring ring, int i, int level)
            {
                float angle = (i + 0.5f + level * twist) * 2f * Mathf.PI / sides;
                return new Vector3(Mathf.Cos(angle) * ring.Radius + ring.Shift, ring.Height, Mathf.Sin(angle) * ring.Radius);
            }
        }

        /// <summary>높이 1인 각진 불꽃. 큰 불길에 작은 불길 셋이 붙어 있고, 아래는 노랗고 끝으로 갈수록 붉다(해골 색표의 노랑-주황 칸).</summary>
        public static Mesh Flame(string name)
        {
            var b = new MeshBuffer();
            Tongue(Vector2.zero, 1f, 1f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float angle = (i * 120f + 20f) * Mathf.Deg2Rad;
                Tongue(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.17f, 0.50f + 0.08f * i, 0.62f, angle);
            }
            return b.Save(name);

            void Tongue(Vector2 at, float height, float width, float lean)
            {
                const float u = .17f;
                var part = new MeshBuffer();
                Lathe(part, new[]
                {
                    new Ring(0f, .13f, new Vector2(u, .225f)), new Ring(.14f, .23f, new Vector2(u, .20f)),
                    new Ring(.36f, .20f, new Vector2(u, .135f), .02f), new Ring(.66f, .10f, new Vector2(u, .07f), .07f),
                    new Ring(1f, 0f, new Vector2(u, .02f), .02f),
                }, 6, 0.5f);
                b.Append(part, Matrix4x4.TRS(At(at, 0f), Quaternion.Euler(0f, -lean * Mathf.Rad2Deg, 0f), new Vector3(width, height, width)));
            }
        }

        /// <summary>길이 1인 뼈. 양 끝이 굵다.</summary>
        public static Mesh Bone(string name, Vector2 uv)
        {
            var b = new MeshBuffer();
            Lathe(b, new[]
            {
                new Ring(-.50f, 0f, uv), new Ring(-.49f, .10f, uv), new Ring(-.38f, .15f, uv), new Ring(-.27f, .07f, uv),
                new Ring(.27f, .07f, uv), new Ring(.38f, .15f, uv), new Ring(.49f, .10f, uv), new Ring(.50f, 0f, uv),
            }, 6);
            return b.Save(name);
        }

        // ---- 메시 저장 ----

        static Mesh Store(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            string path = $"{GeneratedTextures.Dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            Fill(mesh, name, vertices, uvs, triangles);
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void Fill(Mesh mesh, string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        /// <summary>면마다 꼭짓점을 따로 두어 각진 면을 만든다.</summary>
        public class MeshBuffer
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector2> _uvs = new List<Vector2>();
            readonly List<int> _triangles = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = _vertices.Count;
                _vertices.AddRange(new[] { a, b, c, d });
                _uvs.AddRange(new[] { ua, ub, uc, ud });
                _triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
            {
                int i = _vertices.Count;
                _vertices.AddRange(new[] { a, b, c });
                _uvs.AddRange(new[] { uv, uv, uv });
                _triangles.AddRange(new[] { i, i + 1, i + 2 });
            }

            public void Append(MeshBuffer other, Matrix4x4 place)
            {
                int first = _vertices.Count;
                _vertices.AddRange(other._vertices.Select(v => place.MultiplyPoint3x4(v)));
                _uvs.AddRange(other._uvs);
                _triangles.AddRange(other._triangles.Select(t => first + t));
            }

            /// <summary>원점 반대쪽을 바라보게 방향을 맞춘 볼록 다각형.</summary>
            public void Outward(Vector2 uv, params Vector3[] corners)
            {
                Vector3 normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
                bool flip = Vector3.Dot(normal, corners[0] + corners[1] + corners[2]) < 0f;
                for (int i = 1; i + 1 < corners.Length; i++)
                {
                    if (flip) Triangle(corners[0], corners[i + 1], corners[i], uv);
                    else Triangle(corners[0], corners[i], corners[i + 1], uv);
                }
            }

            /// <summary>파일로 남기지 않는 메시. 다른 모델과 합칠 때 쓴다.</summary>
            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh();
                Fill(mesh, name, _vertices, _uvs, _triangles);
                return mesh;
            }

            public Mesh Save(string name) => Store(name, _vertices, _uvs, _triangles);
        }
    }
}
