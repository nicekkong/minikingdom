using UnityEngine;
using UnityEngine.Rendering;

namespace MiniKingdom.Game
{
    /// <summary>
    /// 다친 적, 영웅, 다친 훈련소 병사의 체력 막대를 메시 하나에 모아 한 번에 그린다. 영웅의 막대는 금빛 테두리로 적의 것과 구별되고,
    /// 병사의 막대는 적의 것보다 작고 테두리가 어둡다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HealthBars : MonoBehaviour
    {
        /// <summary>막대가 누구의 것인지.</summary>
        public enum BarKind { Enemy, Hero, Soldier }

        const int Capacity = 192 + 1 + 9; // 초원 마을 19웨이브에는 적이 170명쯤 한꺼번에 있다. 영웅 하나와 훈련소 세 채의 병사 아홉을 더한다
        const int QuadsPerBar = 3;
        const int MaxQuads = Capacity * QuadsPerBar + 24; // 눈금은 왕의 막대에만 있다
        const float NotchWidth = 0.022f;
        const float Width = 0.46f, Height = 0.12f, Border = 0.028f;
        const float TowardsCamera = 2.4f; // 앞에 선 타워에도 가리지 않게 카메라 쪽으로 당긴다
        const float HeroWidth = 1.3f, HeroBorder = 1.5f; // 영웅 막대는 길고 테두리가 굵다
        const float SoldierWidth = 0.68f, SoldierHeight = 0.75f; // 병사 막대는 적의 것보다 짧고 얇다

        static readonly Color32 Edge = Linear(30, 18, 12);
        static readonly Color32 Empty = Linear(96, 52, 36);
        static readonly Color32 Full = Linear(90, 220, 40);
        static readonly Color32 Half = Linear(255, 196, 40);
        static readonly Color32 Low = Linear(244, 66, 46);
        static readonly Color32 Notch = Linear(30, 18, 12);
        static readonly Color32 HeroEdge = Linear(255, 206, 70);

        static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 200f);

        // 꼭짓점 색은 텍스처와 달리 자동으로 변환되지 않으므로 선형 값으로 바꿔 넣는다.
        static Color32 Linear(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;

        readonly Vector3[] _vertices = new Vector3[MaxQuads * 4];
        readonly Color32[] _colors = new Color32[MaxQuads * 4];
        readonly BarKind[] _kinds = new BarKind[Capacity];
        readonly Vector2[] _sizes = new Vector2[Capacity];
        readonly Color32[] _edges = new Color32[Capacity];
        Mesh _mesh;
        Vector3 _right, _up, _eye;
        float _scale;
        int _count;
        int _quads;

        /// <summary>지금 그리고 있는 막대 수.</summary>
        public int Count => _count;

        /// <summary>i번째 막대의 주인.</summary>
        public BarKind KindOf(int i) => _kinds[i];

        /// <summary>i번째 막대의 테두리를 포함한 너비와 높이(크기 배율을 곱하기 전, 월드).</summary>
        public Vector2 SizeOf(int i) => _sizes[i];

        /// <summary>i번째 막대의 테두리 색.</summary>
        public Color32 EdgeOf(int i) => _edges[i];

        /// <summary>새 프레임의 막대를 모으기 시작한다.</summary>
        public void Begin(Transform view)
        {
            if (_mesh == null) CreateMesh();
            _count = 0;
            _quads = 0;
            _right = view.right;
            _up = view.up;
            _eye = view.position;
        }

        /// <summary>size는 막대의 크기 배율이다. 왕처럼 큰 적은 크게 그린다. notches개의 눈금이 막대를 똑같이 나눈다(왕이 병사를 부르는 자리).</summary>
        public void Add(Vector3 centre, float fraction, float size = 1f, int notches = 0) => Add(BarKind.Enemy, centre, fraction, size, notches, Width, Height, Border, Edge);

        /// <summary>영웅의 막대. 적의 막대보다 길고 금빛 테두리를 두른다.</summary>
        public void AddHero(Vector3 centre, float fraction) => Add(BarKind.Hero, centre, fraction, 1f, 0, Width * HeroWidth, Height, Border * HeroBorder, HeroEdge);

        /// <summary>훈련소 병사의 막대. 적의 막대보다 짧고 얇으며 금빛이 아니다.</summary>
        public void AddSoldier(Vector3 centre, float fraction) => Add(BarKind.Soldier, centre, fraction, 1f, 0, Width * SoldierWidth, Height * SoldierHeight, Border, Edge);

        void Add(BarKind kind, Vector3 centre, float fraction, float size, int notches, float width, float height, float border, Color32 edge)
        {
            if (_count >= Capacity || _quads + QuadsPerBar + notches > MaxQuads) return;
            // 시선을 따라 당기고 그만큼 줄이면 화면에서의 자리와 크기는 그대로다.
            Vector3 toEye = _eye - centre;
            float share = TowardsCamera / toEye.magnitude;
            centre += toEye * share;
            _scale = (1f - share) * size;
            Color32 color = fraction > 0.6f ? Full : fraction > 0.3f ? Half : Low;
            float half = width * 0.5f, inner = half - border, tall = height * 0.5f + border - Border;
            Quad(centre, -half, half, tall, edge);
            Quad(centre, -inner, inner, tall - border, Empty);
            Quad(centre, -inner, Mathf.Lerp(-inner, inner, Mathf.Clamp(fraction, 0.06f, 1f)), tall - border, color);
            for (int i = 1; i <= notches; i++)
            {
                float x = Mathf.Lerp(-inner, inner, (float)i / (notches + 1));
                Quad(centre, x - NotchWidth * 0.5f, x + NotchWidth * 0.5f, tall - border, Notch);
            }
            _kinds[_count] = kind;
            _sizes[_count] = new Vector2(width, tall * 2f);
            _edges[_count] = edge;
            _count++;
        }

        public void End()
        {
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            // 삼각형은 처음 만든 것을 앞에서부터 쓰는 만큼만 그린다.
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, _quads * 6), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.bounds = Everywhere;
        }

        void Quad(Vector3 centre, float left, float right, float halfHeight, Color32 color)
        {
            int v = _quads++ * 4;
            Vector3 up = _up * (halfHeight * _scale), along = _right * _scale;
            _vertices[v] = centre + along * left - up;
            _vertices[v + 1] = centre + along * left + up;
            _vertices[v + 2] = centre + along * right + up;
            _vertices[v + 3] = centre + along * right - up;
            for (int i = 0; i < 4; i++) _colors[v + i] = color;
        }

        void CreateMesh()
        {
            _mesh = new Mesh { name = "Health Bars", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            var triangles = new ushort[MaxQuads * 6];
            for (int q = 0; q < MaxQuads; q++)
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
            _mesh.SetIndices(triangles, MeshTopology.Triangles, 0, false);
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
