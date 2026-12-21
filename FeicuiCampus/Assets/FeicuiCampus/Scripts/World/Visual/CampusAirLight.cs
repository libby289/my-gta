using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace FeicuiCampus
{
    // Both passes read URP-owned textures. The opaque copy is made after the sky/air
    // and before the wet pavement, so we never sample the attachment we are writing.
    internal sealed class CampusAirLight : ScriptableRenderPass
    {
        private sealed class PassData { internal Material material; internal int index; }
        private readonly Material _material;
        private readonly bool _pavement;

        internal CampusAirLight(Material material, bool pavement = false)
        {
            _material = material;
            _pavement = pavement;
            renderPassEvent = pavement ? RenderPassEvent.BeforeRenderingTransparents : RenderPassEvent.AfterRenderingSkybox;
            ConfigureInput(pavement ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color : ScriptableRenderPassInput.Depth);
            if (pavement) SetPavementResponse(.72f, .78f, .92f);
            else SetAirResponse(.86f);
        }

        internal void SetAirResponse(float response)
        {
            if (_material) _material.SetFloat("_CampusAirResponse", Mathf.Clamp(response, .35f, 1.25f));
        }

        internal void SetPavementResponse(float wetness, float reflection, float distanceFade)
        {
            if (!_material) return;
            _material.SetFloat("_CampusWetness", Mathf.Clamp01(wetness));
            _material.SetFloat("_CampusReflection", Mathf.Clamp(reflection, .35f, 1.25f));
            _material.SetFloat("_CampusWetDistanceFade", Mathf.Clamp(distanceFade, .45f, 1.5f));
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var auxiliary = _pavement ? resources.cameraOpaqueTexture : resources.mainShadowsTexture;
            if (!resources.cameraDepthTexture.IsValid() || !auxiliary.IsValid()) return;
            string label = _pavement ? "Campus · after rain" : "Campus · sunlit air";
            using var builder = graph.AddRasterRenderPass<PassData>(label, out var pass);
            pass.material = _material;
            pass.index = _pavement ? 1 : 0;
            builder.UseTexture(resources.cameraDepthTexture);
            builder.UseTexture(auxiliary);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                context.cmd.DrawProcedural(Matrix4x4.identity, data.material, data.index, MeshTopology.Triangles, 3));
        }
    }
}
