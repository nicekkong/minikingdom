using UnityEngine;
using UnityEngine.Rendering;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 번개 줄과 광선처럼 빛나는 띠와 빛 덩이를 메시 하나에 모아 한 번에 그린다. 모두 늘 카메라를 향한다.
    /// 프레임마다 Begin, Add, End로 새로 채우며 메모리를 새로 잡지 않는다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class GlowLines : MonoBehaviour
    {
        /// <summary>한 프레임에 그릴 수 있는 띠 조각의 수. 넘는 것은 그리지 않는다.</summary>
        public const int MaxPieces = 384;

        static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 200f);

        readonly Vector3[] _vertices = new Vector3[MaxPieces * 4];
        readonly Color32[] _colors = new Color32[MaxPieces * 4];
        readonly Vector2[] _uvs = new Vector2[MaxPieces * 4];
        Mesh _mesh;
        Vector3 _eye, _right, _up;
        int _pieces;

        /// <summary>지금 그리고 있는 띠의 수.</summary>
        public int Count { get; private set; }

        public void Begin(Transform view)
        {
            if (_mesh == null) CreateMesh();
            _eye = view.position;
            _right = view.right;
            _up = view.up;
            _pieces = 0;
            Count = 0;
        }

        /// <summary>
        /// from에서 to까지 pieces조각으로 꺾인 띠. jag는 꺾이는 정도(월드), seed가 같으면 같은 모양이다.
        /// 띠의 가운데가 가장 밝고 가장자리로 갈수록 옅다(색은 꼭짓점 색으로 준다).
        /// </summary>
        public void Add(Vector3 from, Vector3 to, float width, Color32 color, float jag = 0f, int seed = 0, int pieces = 1)
        {
            if (_pieces + pieces > MaxPieces) return;
            Vector3 along = to - from;
            Vector3 side = Vector3.Cross(along, _eye - (from + to) * 0.5f);
            if (side.sqrMagnitude < 1e-8f) return;
            side = side.normalized;
            Vector3 half = side * (width * 0.5f);
            Vector3 last = from;
            for (int i = 1; i <= pieces; i++)
            {
                Vector3 next = from + along * ((float)i / pieces);
                if (i < pieces) next += side * (jag * EnemyView.Spread(seed * 31 + i, seed));
                Piece(last - half, last + half, next + half, next - half, color, 0.5f, 0.5f);
                last = next;
            }
            Count++;
        }

        /// <summary>at에 동그랗게 번지는 빛. size는 지름이다.</summary>
        public void AddGlow(Vector3 at, float size, Color32 color)
        {
            if (_pieces >= MaxPieces) return;
            Vector3 r = _right * (size * 0.5f), u = _up * (size * 0.5f);
            Piece(at - r - u, at + r - u, at + r + u, at - r + u, color, 0f, 1f);
            Count++;
        }

        public void End()
        {
            if (_mesh == null) CreateMesh();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            // 삼각형은 처음 만든 것을 앞에서부터 쓰는 만큼만 그린다.
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _pieces * 6), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.bounds = Everywhere;
        }

        /// <summary>아무것도 그리지 않는다.</summary>
        public void Clear()
        {
            if (_mesh == null) CreateMesh();
            _pieces = 0;
            Count = 0;
            End();
        }

        // u는 가로지르는 방향(0과 1이 가장자리)이다. 띠는 v를 가운데(0.5)에 두어 길이 방향으로는 옅어지지 않는다.
        void Piece(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, float v0, float v1)
        {
            int v = _pieces * 4;
            _vertices[v] = a;
            _vertices[v + 1] = b;
            _vertices[v + 2] = c;
            _vertices[v + 3] = d;
            _uvs[v] = new Vector2(0f, v0);
            _uvs[v + 1] = new Vector2(1f, v0);
            _uvs[v + 2] = new Vector2(1f, v1);
            _uvs[v + 3] = new Vector2(0f, v1);
            for (int i = 0; i < 4; i++) _colors[v + i] = color;
            _pieces++;
        }

        void CreateMesh()
        {
            _mesh = new Mesh { name = "Glow Lines", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            var triangles = new ushort[MaxPieces * 6];
            for (int q = 0; q < MaxPieces; q++)
            {
                int t = q * 6, v = q * 4;
                triangles[t] = (ushort)v;
                triangles[t + 1] = (ushort)(v + 1);
                triangles[t + 2] = (ushort)(v + 2);
                triangles[t + 3] = (ushort)v;
                triangles[t + 4] = (ushort)(v + 2);
                triangles[t + 5] = (ushort)(v + 3);
            }
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetIndices(triangles, MeshTopology.Triangles, 0, false);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        void OnDestroy()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }
    }
}
