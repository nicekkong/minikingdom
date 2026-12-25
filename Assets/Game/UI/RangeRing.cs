using System.Collections.Generic;
using MiniKingdom.Core;
using UnityEngine;

namespace MiniKingdom.Game
{
    public enum RingLook { Selected, Valid, Invalid }

    /// <summary>
    /// 바닥에 그리는 사거리 원. 지을 수 없는 자리에서는 색뿐 아니라 점선으로도 구별된다.
    /// 사거리가 없는 타워(현상금 갈래가 아닌 금광)는 고른 타워의 원을 그리지 않고, 놓을 때는 자리만 그린다.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class RangeRing : MonoBehaviour
    {
        const int Segments = 144;
        const int DashLength = 4; // 칸 수. 그린 만큼 비운다.
        const float Height = 0.05f;
        const float LineWidth = 0.09f;
        const float OutlineWidth = 0.05f;

        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();
        Mesh _mesh;
        TowerStats _stats;
        RingLook _look;

        public bool Visible => gameObject.activeSelf;
        public RingLook Look => _look;

        public void Show(Vec2 centre, TowerStats stats, RingLook look)
        {
            if (stats.Range <= 0f && look == RingLook.Selected)
            {
                Hide();
                return;
            }
            transform.position = new Vector3(centre.X, Height, centre.Y);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (_mesh != null && _stats == stats && _look == look) return;
            _stats = stats;
            _look = look;
            Rebuild();
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }

        void Rebuild()
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "range", hideFlags = HideFlags.DontSave };
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            Color line, dark, fill;
            switch (_look)
            {
                case RingLook.Valid:
                    line = new Color(.72f, 1f, .42f, 1f); dark = new Color(.04f, .20f, .03f, .75f); fill = new Color(.62f, 1f, .35f, .26f);
                    break;
                case RingLook.Invalid:
                    line = new Color(1f, .20f, .12f, 1f); dark = new Color(.25f, .01f, .01f, .75f); fill = new Color(1f, .10f, .06f, .30f);
                    break;
                default:
                    line = new Color(1f, .90f, .58f, 1f); dark = new Color(.22f, .11f, .03f, .70f); fill = new Color(1f, .90f, .55f, .20f);
                    break;
            }
            bool dashed = _look == RingLook.Invalid;
            if (_stats.Range > 0f)
            {
                Band(_stats.MinRange, _stats.Range, fill, false);
                Line(_stats.Range, line, dark, dashed);
            }
            if (_stats.MinRange > 0f) Line(_stats.MinRange, line, dark, true);
            if (_look != RingLook.Selected) Band(0f, TowerCatalog.Radius, new Color(line.r, line.g, line.b, .55f), false);

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();
        }

        void Line(float radius, Color line, Color dark, bool dashed)
        {
            Band(radius - LineWidth - OutlineWidth, radius + OutlineWidth, dark, dashed);
            Band(radius - LineWidth, radius, line, dashed);
        }

        void Band(float inner, float outer, Color color, bool dashed)
        {
            int first = _vertices.Count;
            Color linear = color.linear; // 꼭짓점 색은 변환 없이 선형으로 쓰인다
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _vertices.Add(direction * inner);
                _vertices.Add(direction * outer);
                _colors.Add(linear);
                _colors.Add(linear);
            }
            for (int i = 0; i < Segments; i++)
            {
                if (dashed && i / DashLength % 2 == 1) continue;
                int a = first + i * 2;
                _triangles.Add(a); _triangles.Add(a + 2); _triangles.Add(a + 1);
                _triangles.Add(a + 1); _triangles.Add(a + 2); _triangles.Add(a + 3);
            }
        }
    }
}
