using TideWaterSystem;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tide Rendering Data Class
/// Used to store and manage various rendering textures and parameters required for tide water system rendering
/// </summary>
public class TideRenderingData
{
    /// <summary>
    /// Constructor - Initialize tide rendering data
    /// </summary>
    /// <param name="targetRT">Target render texture</param>
    /// <param name="normalRT">Normal render texture</param>
    /// <param name="depthRT">Depth render texture</param>
    /// <param name="activeRT">Active render texture</param>
    /// <param name="cmd">Command buffer</param>
    /// <param name="camera">Camera</param>
    public TideRenderingData(RenderTexture targetRT, RenderTexture normalRT, RenderTexture depthRT, RenderTexture activeRT, CommandBuffer cmd, Camera camera)
    {
        this.targetRT = targetRT;
        this.normalRT = normalRT;
        this.depthRT = depthRT;
        this.cmd = cmd;
        this.camera = camera;
        this.camera = camera;
        this.activeRT = activeRT;
    }
    
    // Render texture fields
    public RenderTexture targetRT;        // Target render texture
    public RenderTexture normalRT;        // Normal render texture
    public RenderTexture depthRT;         // Depth render texture
    public RenderTexture activeRT;        // Active render texture
    public RenderTexture motionVectorRT;  // Motion vector render texture
    public RenderTexture albedoRT;        // Albedo render texture
    public RenderTexture metallicRT;      // Metallic render texture
    public RenderTexture sparseLightLevelRT; // Sparse light level render texture

    // Rendering related fields
    public CommandBuffer cmd;             // Command buffer
    public Camera camera;                 // Camera

    /// <summary>
    /// Set screen space utilities compute shader data
    /// Set various parameters for compute shader, including time, screen size, textures, camera parameters, etc.
    /// </summary>
    /// <param name="computeShader">Compute shader to set parameters for</param>
    /// <param name="kernel">Compute shader kernel index</param>
    public void SetScreenSpaceUtilitiesCSData(ComputeShader computeShader, int kernel)
    {
        CommandBuffer cmd = this.cmd;
        RenderTexture targetRT = this.targetRT;
        ComputeShader targetCS = computeShader;
        
        // Set time seed parameter
        cmd.SetComputeFloatParam(targetCS, "_TimeSeed", Time.time);
        
        // Set screen size parameters
        cmd.SetComputeIntParam(targetCS, "_ScreenWidth", targetRT.width);
        cmd.SetComputeIntParam(targetCS, "_ScreenHeight", targetRT.height);
        
        // Set G-Buffer texture parameters
        cmd.SetComputeTextureParam(targetCS, kernel, "_GbufferDepthTexture", depthRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_GbufferNormalTexture", normalRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_GbufferActiveTexture", activeRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_SparseLightLevel", sparseLightLevelRT);
        
        // Set noise texture parameters
        cmd.SetComputeTextureParam(targetCS, kernel, "_NoiseTex", ResourceManager.Instance.noiseTex_Gaussian_256);
        cmd.SetComputeFloatParam(targetCS, "_NoiseSize_X", ResourceManager.Instance.noiseTex_Gaussian_256.width);
        cmd.SetComputeFloatParam(targetCS, "_NoiseSize_Y", ResourceManager.Instance.noiseTex_Gaussian_256.height);
        
        // Set camera far clip plane parameter
        cmd.SetComputeFloatParam(targetCS, "_FarClipPlane", camera.farClipPlane);
        cmd.SetComputeFloatParam(targetCS, "_NearClipPlane", camera.nearClipPlane);
        
        // Set active render texture size parameter
        cmd.SetComputeIntParams(targetCS, "_GbufferActiveRTSize", new int[] { activeRT.width, activeRT.height });
        
        // Calculate Z buffer parameters
        float near = camera.nearClipPlane;
        float far = camera.farClipPlane;
        Vector4 zBufferParams;
        zBufferParams = new Vector4(-1 + far / near, 1, (-1 + far / near) / far, 1 / far);  
        
        // Set camera transform parameters
        cmd.SetComputeVectorParam(targetCS, "_CameraPosition", camera.transform.position);
        cmd.SetComputeVectorParam(targetCS, "_CameraDirection", camera.transform.forward);
        cmd.SetComputeVectorParam(targetCS, "_ZBufferParams", zBufferParams);
        
        // Set projection and view matrix parameters
        cmd.SetComputeMatrixParam(targetCS, "_ProjectionMatrixInverse", camera.projectionMatrix.inverse);
        cmd.SetComputeMatrixParam(targetCS, "_ViewMatrixInverse", camera.cameraToWorldMatrix);
        cmd.SetComputeMatrixParam(targetCS, "_ProjectionMatrix", camera.projectionMatrix);
        cmd.SetComputeMatrixParam(targetCS, "_ViewMatrix", camera.worldToCameraMatrix);
        
        // Set render texture parameters
        cmd.SetComputeTextureParam(targetCS, kernel, "_TargetRT", targetRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_ActiveRT", activeRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_DepthRT", depthRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_NormalRT", normalRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_MotionVectorRT", motionVectorRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_AlbedoRT", albedoRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_MetallicRT", metallicRT);
        cmd.SetComputeTextureParam(targetCS, kernel, "_SparseLightLevel", sparseLightLevelRT);
    }
}