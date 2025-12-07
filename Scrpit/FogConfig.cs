using System;
using UnityEngine;
using UnityEngine.Rendering;
[Serializable]
public class FogConfig
{
    public bool fogEnable;
    public float density;
    public Color fogColor;
    public float densityFalloff;
    public float heightScale;

    public void SetFogParam(TideRenderingData tideRenderingData, ComputeShader computeShader, int kernel)
    {
        CommandBuffer cmd = tideRenderingData.cmd;
        cmd.SetComputeFloatParam(computeShader, "_FogDensity", density);
        cmd.SetComputeFloatParam(computeShader, "_FogDensityFalloff", densityFalloff);
        cmd.SetComputeFloatParam(computeShader, "_FogHeightScale", heightScale);
        cmd.SetComputeVectorParam(computeShader, "_FogColor", fogColor);
        cmd.SetComputeIntParam(computeShader, "_FogEnable", fogEnable ? 1 : 0);
    }
}
