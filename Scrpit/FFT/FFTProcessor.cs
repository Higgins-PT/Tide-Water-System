using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TideWaterSystem
{
    public class FFTProcessor
    {
        public static class FFTUtils
        {
            private const int MinSize = 8;
            private const int MaxSize = 1024;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool IsValidFftSize(int v)
                => v >= MinSize && v <= MaxSize && (v & (v - 1)) == 0;
        }
        public Dictionary<int, RenderTexture> butterflyTexs = new Dictionary<int, RenderTexture>();
        public RenderTexture InitButterflyGraph(TideRenderingData tideRenderingData, int texSize)
        {
            ComputeShader computeShader = ResourceManager.Instance.FFTCompute;
            int kernel_Execute = computeShader.FindKernel("ButtlerflyCreate"); 
            CommandBuffer cmd = tideRenderingData.cmd;
            int lenght = (int)Mathf.Log(texSize, 2);
            RenderTexture butterflyTex = GPUResourceManager.Instance.GetRT("butterflyTex", lenght, texSize, RenderTextureFormat.ARGBFloat);
            cmd.SetComputeTextureParam(computeShader, kernel_Execute, "_ButterflyGraph", butterflyTex);
            cmd.SetComputeIntParam(computeShader, "_TexSize", texSize);
            cmd.DispatchCompute(computeShader, kernel_Execute, lenght, texSize / 8 / 2, 1);
            return butterflyTex;
        }
        private RenderTexture TryGetButterflyGraph(TideRenderingData tideRenderingData, int texSize)
        {
            if (butterflyTexs.TryGetValue(texSize, out RenderTexture butterflyTex))
                return butterflyTex;
            if(!FFTUtils.IsValidFftSize(texSize))
                throw new ArgumentOutOfRangeException(
                    nameof(texSize),
                    $"ComputeFFT requires power of 2 sizes between 8 and 1024 (8,16,32,64,128,256,512,1024). " +
                    $"Current size is {texSize}");
            butterflyTex = InitButterflyGraph(tideRenderingData, texSize);
            butterflyTexs.Add(texSize, butterflyTex);
            return butterflyTexs[texSize];
        }
        public void ComputeFFT(TideRenderingData tideRenderingData, RenderTexture source)
        {
            ComputeFFT(tideRenderingData, source, source);
        }
        public void ComputeFFT(TideRenderingData tideRenderingData, RenderTexture source, RenderTexture target)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            if (source.width != source.height)
                throw new ArgumentException(
                    $"ComputeFFT does not support non-square textures. Current size is {source.width}x{source.height}",
                    nameof(source));
            if(!FFTUtils.IsValidFftSize(source.width))
                throw new ArgumentOutOfRangeException(
                    nameof(source),
                    $"ComputeFFT requires power of 2 sizes between 8 and 1024 (8,16,32,64,128,256,512,1024). " +
                    $"Current size is {source.width}");

            ComputeShader computeShader = ResourceManager.Instance.FFTCompute;
            int kernel_Execute = computeShader.FindKernel("ExecuteFFT");
            CommandBuffer commandBuffer = tideRenderingData.cmd;
            int texSize = source.width;
            RenderTexture temTex_1 = GPUResourceManager.Instance.GetRT("FFTTemTex_1", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture temTex_2 = GPUResourceManager.Instance.GetRT("FFTTemTex_2", texSize, texSize, RenderTextureFormat.RGFloat);
            int lenght = (int)Mathf.Log(source.width, 2);
            RenderTexture butterflyTex = TryGetButterflyGraph(tideRenderingData, texSize);
            commandBuffer.Blit(source, temTex_1);
            int kernelIndex = kernel_Execute + (lenght - 3) * 2;
            if (kernelIndex < 4 || kernelIndex > 24)
                throw new InvalidOperationException($"Kernel index {kernelIndex} is out of valid range");
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_FFTCenterValue_1", temTex_1);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_FFTCenterValue_2", temTex_2);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_ButterflyGraph", butterflyTex);
            commandBuffer.DispatchCompute(computeShader, kernelIndex, 1, texSize, 1);

            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_FFTCenterValue_1", temTex_1);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_FFTCenterValue_2", temTex_2);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_ButterflyGraph", butterflyTex);
            commandBuffer.DispatchCompute(computeShader, kernelIndex + 1, texSize, 1, 1);

            int kernel_FFTShift = computeShader.FindKernel("FFTShift");
            commandBuffer.SetComputeTextureParam(computeShader, kernel_FFTShift, "_FFTCenterValue_1", temTex_1);
            commandBuffer.SetComputeTextureParam(computeShader, kernel_FFTShift, "_FFTCenterValue_2", temTex_2);
            CommandBufferHelper.DispatchCompute_RT(commandBuffer, computeShader, temTex_2, kernel_FFTShift, 8);
            commandBuffer.Blit(temTex_1, target);
        }
        public void ComputeIFFT(TideRenderingData tideRenderingData, RenderTexture source, bool scale = false)
        {
            ComputeIFFT(tideRenderingData, source, source, scale);
        }
        public void ComputeIFFT(TideRenderingData tideRenderingData, RenderTexture source, RenderTexture target, bool scale = false)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            if (source.width != source.height)
                throw new ArgumentException(
                    $"ComputeIFFT does not support non-square textures. Current size is {source.width}x{source.height}",
                    nameof(source));

            if (!FFTUtils.IsValidFftSize(source.width))
                throw new ArgumentOutOfRangeException(
                    nameof(source),
                    $"ComputeIFFT requires power of 2 sizes between 8 and 1024 (8,16,32,64,128,256,512,1024). " +
                    $"Current size is {source.width}");

            ComputeShader computeShader = ResourceManager.Instance.IFFTCompute;
            int kernel_Execute = computeShader.FindKernel("ExecuteIFFT"); 
            CommandBuffer commandBuffer = tideRenderingData.cmd;
            int texSize = source.width;
            RenderTexture temTex_1 = GPUResourceManager.Instance.GetRT("IFFTTemTex_1", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture temTex_2 = GPUResourceManager.Instance.GetRT("IFFTTemTex_2", texSize, texSize, RenderTextureFormat.RGFloat);
            int lenght = (int)Mathf.Log(source.width, 2);
            RenderTexture butterflyTex = TryGetButterflyGraph(tideRenderingData, texSize);
            commandBuffer.Blit(source, temTex_1);
            int kernelIndex = kernel_Execute + (lenght - 3) * 2;

            if (kernelIndex < 4 || kernelIndex > 24)
                throw new InvalidOperationException($"Kernel index {kernelIndex} is out of valid range");

            if (scale)
            {
                commandBuffer.SetComputeFloatParam(computeShader, "_Scale", 1f);
            }
            else
            {
                commandBuffer.SetComputeFloatParam(computeShader, "_Scale", 0f);
            }

            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_IFFTCenterValue_1", temTex_1);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_IFFTCenterValue_2", temTex_2);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex, "_ButterflyGraph", butterflyTex);
            commandBuffer.DispatchCompute(computeShader, kernelIndex, 1, texSize, 1);

 
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_IFFTCenterValue_1", temTex_1);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_IFFTCenterValue_2", temTex_2);
            commandBuffer.SetComputeTextureParam(computeShader, kernelIndex + 1, "_ButterflyGraph", butterflyTex);
            commandBuffer.DispatchCompute(computeShader, kernelIndex + 1, texSize, 1, 1);

            commandBuffer.Blit(temTex_1, target);
        }

    }
}