using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.UI;
using UnityEngine.Rendering.RendererUtils;
using Unity.Mathematics;

namespace TideWaterSystem {
    public class TideRendererFeature : ScriptableRendererFeature
    {
        class TideRenderPass : ScriptableRenderPass
        {
            public static Material motionVectorMat;
            private class PassData
            {
                public TextureHandle renderingTexture;
                public TextureHandle activeColorTexture;
                public TextureHandle normalTexture;
                public TextureHandle depthTexture;
                public Camera camera;
                public RenderGraph renderGraph;
                public ContextContainer frameData;
            }
            public static bool IsSceneCamera(Camera cam)
            {
                if (cam == null) return false;
#if UNITY_EDITOR
                switch (cam.cameraType)
                {
                    case CameraType.Preview:
                    case CameraType.Reflection:
                    case CameraType.VR:
                        return false;
                }
#endif
                if(cam.name == "CubeCamera")
                {
                    return false;
                }
                if (cam.cameraType == CameraType.SceneView)
                    return true;

                if (cam.cameraType == CameraType.Game)
                    return true;

                return false;
            }
            static void ExecutePass(PassData data, UnsafeGraphContext context)
            {
                if (IsSceneCamera(data.camera))
                {
                    var cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                    cmd.Blit(data.activeColorTexture, data.renderingTexture);
                    if (data.camera == null)
                    {
                        return;
                    }
                    TideRenderingData tideRenderingData = new TideRenderingData(data.renderingTexture, data.normalTexture, data.depthTexture, data.activeColorTexture, cmd, data.camera);
                    TideManager.Instance.ExecuteRendering(tideRenderingData);
                    cmd.Blit(data.renderingTexture, data.activeColorTexture);
                }
            }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                const string passName = "Photon Render Pass";
                using (var builder = renderGraph.AddUnsafePass<PassData>(passName, out var passData))
                {
                    UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                    UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                    TextureDesc rgDesc = new TextureDesc(cameraData.cameraTargetDescriptor.width, cameraData.cameraTargetDescriptor.height);
                    rgDesc.name = "_CameraDepthTexture";
                    rgDesc.dimension = cameraData.cameraTargetDescriptor.dimension;
                    rgDesc.clearBuffer = false;
                    rgDesc.autoGenerateMips = true;
                    rgDesc.useMipMap = true;
                    rgDesc.msaaSamples = MSAASamples.None;
                    rgDesc.filterMode = FilterMode.Bilinear;
                    rgDesc.wrapMode = TextureWrapMode.Clamp;
                    rgDesc.enableRandomWrite = true;        
                    rgDesc.bindTextureMS = cameraData.cameraTargetDescriptor.bindMS;
                    rgDesc.colorFormat = cameraData.cameraTargetDescriptor.graphicsFormat;
                    rgDesc.depthBufferBits = 0;
                    rgDesc.isShadowMap = false;
                    passData.renderingTexture = renderGraph.CreateTexture(rgDesc);
                    passData.activeColorTexture = resourceData.activeColorTexture;
                    passData.camera = cameraData.camera;
                    passData.normalTexture = resourceData.cameraNormalsTexture;
                    passData.depthTexture = resourceData.cameraDepthTexture;
                    passData.renderGraph = renderGraph;
                    passData.frameData = frameData;
                    builder.UseTexture(passData.activeColorTexture, AccessFlags.ReadWrite);
                    builder.UseTexture(passData.renderingTexture, AccessFlags.ReadWrite);
                    builder.UseTexture(passData.normalTexture, AccessFlags.Read);
                    builder.UseTexture(passData.depthTexture, AccessFlags.ReadWrite);
                    builder.AllowPassCulling(false);
                    ConfigureInput(ScriptableRenderPassInput.Motion | ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
                    builder.SetRenderFunc((PassData data, UnsafeGraphContext context) => ExecutePass(data, context));
                }
            }

            public override void OnCameraCleanup(CommandBuffer cmd)
            {
            }
        }

        TideRenderPass m_ScriptablePass;
        public RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        /// <inheritdoc/>
        public override void Create()
        {
            m_ScriptablePass = new TideRenderPass();
            m_ScriptablePass.renderPassEvent = renderPassEvent;
        }


        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            renderer.EnqueuePass(m_ScriptablePass);
        }
    }

}