using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace TideWaterSystem
{
    public class SpectrogramGenerator
    {
        public SpectrogramCascade spectrogramCascade;

        /// <summary>
        /// 获取或创建基于数据参数的频谱级联
        /// </summary>
        public void GetSpectrogramCascade(TideRenderingData tideRenderingData, SpectrogramCascadeData data)
        {
            if (spectrogramCascade == null)
            {
                spectrogramCascade = new SpectrogramCascade(data);
                spectrogramCascade.GenerateSpectrogram(tideRenderingData);
            }
            if (!spectrogramCascade.CompareData(data))
            {
                if (spectrogramCascade.CheckResetRT(data))
                {
                    spectrogramCascade.Release();
                    spectrogramCascade = new SpectrogramCascade(data);
                }
                // 只需要发生变化时更新初始频谱图
                spectrogramCascade.GenerateSpectrogram(tideRenderingData);
            }
            spectrogramCascade.SetData(data);
        }

        /// <summary>
        /// 更新下一帧的波浪数据
        /// </summary>
        public void UpdateNextFrame(TideRenderingData tideRenderingData)
        {
            spectrogramCascade.CalculateNextFrame(tideRenderingData);
        }

        /// <summary>
        /// 释放频谱级联资源
        /// </summary>
        public void Release()
        {
            spectrogramCascade.Release();
        }
    }

    [SerializeField]
    public class SpectrogramCascadeData
    {
        public int texSize;
        public int cascadeCount;
        public float[] frequencyScales;   // ← 改为数组
        public float oceanDepth;
        public float fetch;
        public float windSpeed;
        public float gammar;
        public float scale;
        public float swellStrength;
        public float windDir;
        public float time;
        public float windSpreadScale;
        public float compScale;
    }

    public class SpectrogramCascade
    {
        public List<RenderTexture> spectrogramTextures_T0SpecTex = new List<RenderTexture>();
        public List<RenderTexture> spectrogramTextures_WaveData = new List<RenderTexture>();
        public ComputeBuffer posOffestTex_All;
        public RenderTexture norOffestTex_All;

        private NativeArray<Vector4> posOffestReadbackCPU;
        private bool posOffestReadbackInFlight;
        private AsyncGPUReadbackRequest posOffestPendingReq;


        //--------------------------------
        public int cascadeCount = 0;
        public int texSize;

        public float[] frequencyScales;
        public float[] bufferOffests;

        public float oceanDepth;
        public float fetch;
        public float windSpeed;
        public float gammar;
        public float scale;
        public float swellStrength;
        public float windDir;
        public float time;
        public float windSpreadScale;
        public float compScale;

        /// <summary>
        /// 构造函数 - 使用数据参数初始化级联
        /// </summary>
        public SpectrogramCascade(SpectrogramCascadeData data)
        {
            this.texSize = data.texSize;
            this.cascadeCount = data.cascadeCount;
            this.frequencyScales = data.frequencyScales; 
            this.oceanDepth = data.oceanDepth;
            this.fetch = data.fetch;
            this.windSpeed = data.windSpeed;
            this.gammar = data.gammar;
            this.scale = data.scale;
            this.swellStrength = data.swellStrength;
            this.windDir = data.windDir;
            this.time = data.time;
            this.windSpreadScale = data.windSpreadScale;
            this.compScale = data.compScale;
            Initialize();
        }

        /// <summary>
        /// 检查渲染纹理是否需要基于尺寸变化重置
        /// </summary>
        public bool CheckResetRT(SpectrogramCascadeData data)
        {
            if (texSize != data.texSize || cascadeCount != data.cascadeCount)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 使用新数据更新级联参数
        /// </summary>
        public void SetData(SpectrogramCascadeData data)
        {
            this.frequencyScales = data.frequencyScales;
            this.oceanDepth = data.oceanDepth;
            this.fetch = data.fetch;
            this.windSpeed = data.windSpeed;
            this.gammar = data.gammar;
            this.scale = data.scale;
            this.swellStrength = data.swellStrength;
            this.windDir = data.windDir;
            this.time = data.time;
            this.windSpreadScale = data.windSpreadScale;
            this.compScale = data.compScale;
        }

        public bool CompareData(SpectrogramCascadeData data)
        {
            if (texSize != data.texSize ||
                cascadeCount != data.cascadeCount ||
                oceanDepth != data.oceanDepth ||
                fetch != data.fetch ||
                windSpeed != data.windSpeed ||
                gammar != data.gammar ||
                scale != data.scale ||
                swellStrength != data.swellStrength ||
                windDir != data.windDir ||
                windSpreadScale != data.windSpreadScale)
            {
                return false;
            }

            if (!EqualsArray(frequencyScales, data.frequencyScales))
            {
                return false;
            }

            return true;
        }

        private static bool EqualsArray(float[] a, float[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        //--------------------------------
        /// <summary>
        /// 释放所有渲染纹理资源
        /// </summary>
        public void Release()
        {
            foreach (var texture in spectrogramTextures_T0SpecTex)
            {
                GPUResourceManager.Instance.ReleaseRT(texture);
            }
            spectrogramTextures_T0SpecTex.Clear();

            foreach (var texture in spectrogramTextures_WaveData)
            {
                GPUResourceManager.Instance.ReleaseRT(texture);
            }
            spectrogramTextures_WaveData.Clear();
        }

        /// <summary>
        /// 初始化渲染纹理列表
        /// </summary>
        public void Initialize()
        {
            for (int i = 0; i < cascadeCount; i++)
            {
                spectrogramTextures_T0SpecTex.Add(GPUResourceManager.Instance.GetRT($"name + \"Spectrogram_T0SpecTex\" + {i}", texSize, texSize, RenderTextureFormat.RGFloat));
                spectrogramTextures_WaveData.Add(GPUResourceManager.Instance.GetRT($"name + \"Spectrogram_WaveData\" + {i}", texSize, texSize, RenderTextureFormat.ARGBFloat));
            }
        }

        /// <summary>
        /// 生成初始频谱图
        /// </summary>
        public void GenerateSpectrogram(TideRenderingData tideRenderingData)
        {
            ComputeShader computeShader = ResourceManager.Instance.phillipsCompute;
            int kernelIndex = computeShader.FindKernel("SpawnPhillipsBase");
            CommandBuffer cmd = tideRenderingData.cmd;

            for (int i = 0; i < cascadeCount; i++)
            {
                cmd.SetComputeTextureParam(computeShader, kernelIndex, "_T0SpecTex", spectrogramTextures_T0SpecTex[i]);
                cmd.SetComputeTextureParam(computeShader, kernelIndex, "_WaveData", spectrogramTextures_WaveData[i]);
                cmd.SetComputeTextureParam(computeShader, kernelIndex, "_NoiseTex", ResourceManager.Instance.noiseTex_Gaussian_256);
                cmd.SetComputeIntParam(computeShader, "_TexSize", (int)texSize);

                float freqScale = frequencyScales[i];
                cmd.SetComputeFloatParam(computeShader, "_FrequencyScale", freqScale);

                cmd.SetComputeFloatParam(computeShader, "_OceanDepth", oceanDepth);
                cmd.SetComputeFloatParam(computeShader, "_Fetch", fetch);
                cmd.SetComputeFloatParam(computeShader, "_WindSpeed", windSpeed);
                cmd.SetComputeFloatParam(computeShader, "_Gammar", gammar);
                cmd.SetComputeFloatParam(computeShader, "_Scale", scale);
                cmd.SetComputeFloatParam(computeShader, "_SwellStrength", swellStrength);
                cmd.SetComputeFloatParam(computeShader, "_WindDir", windDir);
                cmd.SetComputeFloatParam(computeShader, "_Time", time);
                cmd.SetComputeFloatParam(computeShader, "_WindSpreadScale", windSpreadScale);
                cmd.SetComputeFloatParam(computeShader, "_CompScale", compScale);

                CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, spectrogramTextures_T0SpecTex[i], kernelIndex, 8);
            }
        }
        public int GetBufferCount(){
            int mipCount = (int)math.log2(texSize) + 1;
            int finalCount = 0;
            bufferOffests = new float[mipCount];
            for (int i = 0; i < mipCount; i++){
                int thisLevelPlaneCount = (int)Mathf.Pow(texSize / Mathf.Pow(2, i), 2);
                int thisLevelBufferCount = thisLevelPlaneCount * cascadeCount;
                bufferOffests[i] = finalCount;  
                finalCount += thisLevelBufferCount;
            }
            return finalCount;
        }
        /// <summary>
        /// 计算下一帧的波浪数据
        /// </summary>
        public void CalculateNextFrame(TideRenderingData tideRenderingData)
        {
            ComputeShader computeShader = ResourceManager.Instance.phillipsCompute;
            CommandBuffer cmd = tideRenderingData.cmd;

            // 获取kernel
            int kernelIndex_CalculateTimeOffest = computeShader.FindKernel("CalculateTimeOffest");
            int kernelIndex_HandleResult = computeShader.FindKernel("HandleResult");
            int kernelIndex_InputValue = computeShader.FindKernel("InputValue");

            // 创建临时RT
            RenderTexture phillipsOut_X_Z_Temp = GPUResourceManager.Instance.GetRT("phillipsOut_X_Z_Temp", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture phillipsOut_Y_Temp = GPUResourceManager.Instance.GetRT("phillipsOut_Y_Temp", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture phillipsOut_Dzx_Temp = GPUResourceManager.Instance.GetRT("phillipsOut_Dzx_Temp", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture phillipsOut_Dyz_Dyx_Temp = GPUResourceManager.Instance.GetRT("phillipsOut_Dyz_Dyx_Temp", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture phillipsOut_Dxx_Dzz_Temp = GPUResourceManager.Instance.GetRT("phillipsOut_Dxx_Dzz_Temp", texSize, texSize, RenderTextureFormat.RGFloat);
            RenderTexture posOffestTex_Temp = GPUResourceManager.Instance.GetRT("posOffestTex_Temp", texSize, texSize, RenderTextureFormat.ARGBFloat);
            RenderTexture norOffestTex_Temp = GPUResourceManager.Instance.GetRT("norOffestTex_Temp", texSize, texSize, RenderTextureFormat.ARGBFloat);
            
            // 创建整合RT
            int bufferCount = GetBufferCount();
            posOffestTex_All = GPUResourceManager.Instance.GetAdjustableCB("posOffestTex_All", bufferCount, sizeof(float) * 4);
            norOffestTex_All = GPUResourceManager.Instance.GetAdjustableRT("norOffestTex_All", texSize, texSize, RenderTextureFormat.ARGBFloat, volumeDepth: cascadeCount, dimension: TextureDimension.Tex3D, filterMode: FilterMode.Bilinear);

            // 计算下一帧
            for (int i = 0; i < cascadeCount; i++)
            {
                // 计算下一帧的频谱图
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_T0SpecTex", spectrogramTextures_T0SpecTex[i]);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_WaveData", spectrogramTextures_WaveData[i]);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_NoiseTex", ResourceManager.Instance.noiseTex_Gaussian_256);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_PhillipsOut_X_Z", phillipsOut_X_Z_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_PhillipsOut_Y", phillipsOut_Y_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_PhillipsOut_Dzx", phillipsOut_Dzx_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_PhillipsOut_Dyz_Dyx", phillipsOut_Dyz_Dyx_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_CalculateTimeOffest, "_PhillipsOut_Dxx_Dzz", phillipsOut_Dxx_Dzz_Temp);
                cmd.SetComputeFloatParam(computeShader, "_Time", time);
                cmd.SetComputeIntParam(computeShader, "_TexSize", (int)texSize);
                CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, spectrogramTextures_T0SpecTex[i], kernelIndex_CalculateTimeOffest, 8);

                // IFFT
                ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, phillipsOut_X_Z_Temp);
                ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, phillipsOut_Y_Temp);
                ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, phillipsOut_Dzx_Temp);
                ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, phillipsOut_Dyz_Dyx_Temp);
                ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, phillipsOut_Dxx_Dzz_Temp);

                // 计算下一帧的位移和法线
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PhillipsOut_X_Z", phillipsOut_X_Z_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PhillipsOut_Y", phillipsOut_Y_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PhillipsOut_Dzx", phillipsOut_Dzx_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PhillipsOut_Dyz_Dyx", phillipsOut_Dyz_Dyx_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PhillipsOut_Dxx_Dzz", phillipsOut_Dxx_Dzz_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_PosOffestTex", posOffestTex_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_HandleResult, "_NorOffestTex", norOffestTex_Temp);
                cmd.SetComputeFloatParam(computeShader, "_CompScale", compScale);
                cmd.SetComputeIntParam(computeShader, "_TexSize", (int)texSize);
                CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, spectrogramTextures_T0SpecTex[i], kernelIndex_HandleResult, 8);

                // 输入到整合图
                cmd.SetComputeTextureParam(computeShader, kernelIndex_InputValue, "_PosOffestTex", posOffestTex_Temp);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_InputValue, "_NorOffestTex", norOffestTex_Temp);
                cmd.SetComputeBufferParam(computeShader, kernelIndex_InputValue, "_PosOffestTex_All", posOffestTex_All);
                cmd.SetComputeTextureParam(computeShader, kernelIndex_InputValue, "_NorOffestTex_All", norOffestTex_All);
                cmd.SetComputeIntParam(computeShader, "_TexSize", (int)texSize);
                cmd.SetComputeIntParam(computeShader, "_Level", i);
                cmd.SetComputeFloatParam(computeShader, "_Offest", 1f);
                CommandBufferHelper.DispatchCompute_RT(cmd, computeShader, spectrogramTextures_T0SpecTex[i], kernelIndex_InputValue, 8);
            }
            GenerateHizBuffer(tideRenderingData);
        }
        public void GenerateHizBuffer(TideRenderingData tideRenderingData)
        {
            ComputeShader computeShader = ResourceManager.Instance.phillipsCompute;
            CommandBuffer cmd = tideRenderingData.cmd;
            int kernelIndex = computeShader.FindKernel("GenerateHizBuffer");
            cmd.SetComputeBufferParam(computeShader, kernelIndex, "_PosOffestTex_All", posOffestTex_All);
            cmd.SetComputeVectorArrayParam(computeShader, "_BufferOffests", CommandBufferHelper.ToFloat4Array(bufferOffests, 12));
            cmd.SetComputeIntParam(computeShader, "_TexSize", (int)texSize);
            int mipCount = (int)math.log2(texSize);
            for (int i = 0; i < mipCount; i++)
            {
                cmd.SetComputeIntParam(computeShader, "_Level", i);
                cmd.DispatchCompute(computeShader, kernelIndex, Mathf.CeilToInt(texSize / (float)math.pow(2, i + 1) / 8), Mathf.CeilToInt(texSize / (float)math.pow(2, i + 1) / 8), cascadeCount);
            }
        }
        public float[] GetMaxYPerLayerSync()
        {
            if (posOffestTex_All == null || !posOffestTex_All.IsValid() || cascadeCount <= 0)
                return Array.Empty<float>();

            int width = texSize;
            int height = texSize;
            int depth = cascadeCount;
            int totalCount = width * height * depth;

            float[] data = new float[totalCount * 4]; // Vector4 per element
            posOffestTex_All.GetData(data);
            
            float[] layerMax = new float[cascadeCount];

            for (int z = 0; z < cascadeCount; z++)
            {
                float maxY = float.NegativeInfinity;
                int layerBase = z * width * height;
                for (int y = 0; y < height; y++)
                {
                    int rowBase = layerBase + y * width;
                    for (int x = 0; x < width; x++)
                    {
                        int idx = (rowBase + x) * 4; // 4 floats per Vector4
                        float vy = data[idx + 1]; // y component
                        if (vy > maxY) maxY = vy;
                    }
                }
                layerMax[z] = maxY;
            }

            return layerMax;
        }
        public void RequestPosOffestReadback(Action<NativeArray<Vector4>> onComplete)
        {
            if (posOffestTex_All == null || !posOffestTex_All.IsValid())
            {
                onComplete?.Invoke(default);
                return;
            }

            int elemCount = posOffestTex_All.count; // 每个元素一个 Vector4（stride = 16）
            if (!posOffestReadbackCPU.IsCreated || posOffestReadbackCPU.Length != elemCount)
            {
                if (posOffestReadbackCPU.IsCreated) posOffestReadbackCPU.Dispose();
                posOffestReadbackCPU = new NativeArray<Vector4>(elemCount, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }

            if (posOffestReadbackInFlight)
            {
                return;
            }
            posOffestReadbackInFlight = true;

            void OnReqDone(AsyncGPUReadbackRequest req)
            {
                posOffestReadbackInFlight = false;
                posOffestPendingReq = req; 

                if (req.hasError)
                {
                    onComplete?.Invoke(default);
                    return;
                }
                onComplete?.Invoke(posOffestReadbackCPU);
            }

            posOffestPendingReq = AsyncGPUReadback.RequestIntoNativeArray(ref posOffestReadbackCPU, posOffestTex_All, OnReqDone);
        }
    }
}
