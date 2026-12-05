using System.Collections.Generic;
using Game.Combat;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation
{
    /// <summary>
    /// Client: draws a world-space health bar over every damaged monster, all with one quad mesh and one material through
    /// <see cref="Graphics.RenderMeshInstanced{T}(in RenderParams, Mesh, int, T[], int, int)"/>: one draw call per
    /// <see cref="MaxPerBatch"/> bars. Each instance carries its life fill and plates (intact / max) as per-instance
    /// shader properties (<c>_Fill</c>, <c>_Plates</c>, <c>_MaxPlates</c>, filled from MaterialPropertyBlock float arrays);
    /// the ARPG/HealthBar shader turns the quad to face the camera and draws the fill and the plate pips.
    /// </summary>
    /// <remarks>
    /// The instance list is rebuilt from the query every frame, so a monster whose ghost is gone simply isn't in it: there
    /// is no bookkeeping that could outlive an entity or be confused by a reused entity index.
    /// Bars show only once a monster is damaged (<see cref="PresentationMath.ShowBar"/>). Runs only in worlds with
    /// presentation (the client world; not the server world in host mode, and not thin clients).
    /// </remarks>
    [WorldSystemFilter(WorldSystemFilterFlags.Presentation)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public sealed partial class HealthBarSystem : SystemBase
    {
        /// <summary>
        /// Instances per draw call: RenderMeshInstanced's limit with a shader that uses
        /// <c>#pragma instancing_options assumeuniformscaling</c> (511 without it).
        /// </summary>
        public const int MaxPerBatch = 1023;

        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int PlatesId = Shader.PropertyToID("_Plates");
        private static readonly int MaxPlatesId = Shader.PropertyToID("_MaxPlates");
        private static readonly int BarSizeId = Shader.PropertyToID("_BarSize");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int BackColorId = Shader.PropertyToID("_BackColor");
        private static readonly int PlateColorId = Shader.PropertyToID("_PlateColor");
        private static readonly int PlateEmptyColorId = Shader.PropertyToID("_PlateEmptyColor");
        private static readonly int PlateHeightId = Shader.PropertyToID("_PlateHeight");
        private static readonly int RowGapId = Shader.PropertyToID("_RowGap");
        private static readonly int PlateGapId = Shader.PropertyToID("_PlateGap");

        // One set of arrays and one property block per batch: each draw keeps its own data.
        private readonly List<Batch> _batches = new List<Batch>();

        private Mesh _quad;
        private Material _material;      // runtime copy of the presenter's material, so settings never touch the asset
        private Material _materialSource;
        private int _count;

        private sealed class Batch
        {
            public readonly Matrix4x4[] Matrices = new Matrix4x4[MaxPerBatch];
            public readonly float[] Fill = new float[MaxPerBatch];
            public readonly float[] Plates = new float[MaxPerBatch];
            public readonly float[] MaxPlates = new float[MaxPerBatch];
            public readonly MaterialPropertyBlock Properties = new MaterialPropertyBlock();
        }

        protected override void OnCreate()
        {
            RequireForUpdate<MonsterTag>();
        }

        protected override void OnDestroy()
        {
            DestroyRuntimeObjects();
        }

        protected override void OnUpdate()
        {
            CombatPresenter presenter = CombatPresenter.Active;
            if (presenter == null || presenter.Settings == null || presenter.HealthBarMaterial == null)
                return;
            CombatPresentationSettings settings = presenter.Settings;
            if (!EnsureMaterial(presenter.HealthBarMaterial))
                return;
            ApplySettings(settings);
            if (_quad == null)
                _quad = CreateQuad();

            // Gather this frame's bars.
            _count = 0;
            Vector3 lift = new Vector3(0f, settings.BarHeight, 0f);
            foreach (var (health, transform) in SystemAPI.Query<RefRO<Health>, RefRO<LocalToWorld>>().WithAll<MonsterTag>())
            {
                Health h = health.ValueRO;
                if (!PresentationMath.ShowBar(h.LifeFraction, h.Plates, h.MaxPlates, h.IsDead))
                    continue;

                int batchIndex = _count / MaxPerBatch;
                int i = _count % MaxPerBatch;
                if (batchIndex == _batches.Count)
                    _batches.Add(new Batch());
                Batch batch = _batches[batchIndex];

                Vector3 position = (Vector3)transform.ValueRO.Position + lift;
                batch.Matrices[i] = Matrix4x4.Translate(position); // size is a material property: the matrix stays uniform
                batch.Fill[i] = Mathf.Clamp01(h.LifeFraction);
                batch.Plates[i] = h.Plates;
                batch.MaxPlates[i] = h.MaxPlates;
                _count++;
            }

            // Draw them.
            for (int start = 0, b = 0; start < _count; start += MaxPerBatch, b++)
            {
                Batch batch = _batches[b];
                int n = Mathf.Min(MaxPerBatch, _count - start);
                batch.Properties.SetFloatArray(FillId, batch.Fill);   // always the full arrays: a block's array size
                batch.Properties.SetFloatArray(PlatesId, batch.Plates); // is fixed by its first set
                batch.Properties.SetFloatArray(MaxPlatesId, batch.MaxPlates);

                var renderParams = new RenderParams(_material)
                {
                    matProps = batch.Properties,
                    worldBounds = new Bounds(Vector3.zero, new Vector3(100000f, 100000f, 100000f)),
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off,
                    reflectionProbeUsage = ReflectionProbeUsage.Off,
                    motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
                };
                Graphics.RenderMeshInstanced(renderParams, _quad, 0, batch.Matrices, n);
            }
        }

        private bool EnsureMaterial(Material source)
        {
            if (_material != null && _materialSource == source)
                return true;
            DestroySafely(_material);

            _materialSource = source;
            if (!source.enableInstancing)
                Debug.LogWarning("[Presentation] The health bar material '" + source.name + "' has Enable GPU Instancing " +
                                 "off; turning it on for the runtime copy. Turn it on in the material's Inspector.");
            _material = new Material(source) { name = source.name + " (runtime)", enableInstancing = true };
            return true;
        }

        private void ApplySettings(CombatPresentationSettings s)
        {
            _material.SetVector(BarSizeId, new Vector4(s.BarSize.x, s.BarSize.y, 0f, 0f));
            _material.SetColor(FillColorId, s.LifeColor);
            _material.SetColor(BackColorId, s.BackColor);
            _material.SetColor(PlateColorId, s.PlateColor);
            _material.SetColor(PlateEmptyColorId, s.PlateEmptyColor);
            _material.SetFloat(PlateHeightId, s.PlateRowHeight);
            _material.SetFloat(RowGapId, s.RowGap);
            _material.SetFloat(PlateGapId, s.PlateGap);
        }

        /// <summary>A 1 × 1 quad in the XY plane, centred on the origin, UVs 0 to 1 from the bottom left.</summary>
        private static Mesh CreateQuad()
        {
            var mesh = new Mesh { name = "HealthBarQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
            // The shader moves vertices to face the camera; generous bounds keep the quad from being culled.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(4f, 4f, 4f));
            return mesh;
        }

        private void DestroyRuntimeObjects()
        {
            DestroySafely(_material);
            DestroySafely(_quad);
            _material = null;
            _materialSource = null;
            _quad = null;
        }

        private static void DestroySafely(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }
    }
}
