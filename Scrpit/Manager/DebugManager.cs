using System;
using System.Collections;
using System.Linq;
using TideWaterSystem;
using UnityEngine;

namespace TideWaterSystem
{
    public class DebugManager : TideSingleton<DebugManager>
    {
        public ComputeShader debugCompute;
        private bool isRecordingSpectrogramMax;
        private Coroutine spectrogramMaxRecordCoroutine;
        private string lastSpectrogramMaxResultText = string.Empty;
        private float[] lastSpectrogramMaxArray = null;
        public int spectrogramCascadeCount = 1;
        public float[] spectrogramLength;
        public float[] spectrogramHeightLimit;
		// Spectrogram parameters exposed for GetSpectrogramCascade
		public int spectrogramTexSize = 256;
		public float spectrogramOceanDepth = 20f;
		public float spectrogramFetch = 300000f;
		public float spectrogramWindSpeed = 40f;
		public float spectrogramGammar = 3.3f;
		public float spectrogramScale = 0.2f;
		public float spectrogramSwellStrength = 0.7f;
		public float spectrogramWindDir = -29.81f;
		public float spectrogramWindSpreadScale = 1f;
		public float spectrogramCompScale = 1f;
		public bool spectrogramUseRealtime = true;
		public float spectrogramTime = 0f;
        public enum DebugMode
        {
            FFT,
            WorldSpaceReconstruction,
            RayMarchSphere,
            Spectrogram
        }
        public DebugMode debugMode = DebugMode.FFT;
        public void ExecuteDebugRender(TideRenderingData tideRenderingData)
        {
            switch (debugMode)
            {
                case DebugMode.FFT:
                    FFTTest(tideRenderingData);
                    break;
                case DebugMode.WorldSpaceReconstruction:
                    WorldSpaceReconstructionTest(tideRenderingData);
                    break;
                case DebugMode.RayMarchSphere:
                    RayMarchSphereTest(tideRenderingData);
                    break;
                case DebugMode.Spectrogram:
                    SpectrogramTest(tideRenderingData);
                    break;
            }
        }

        #region DebugRelease

        private void FFTTest(TideRenderingData tideRenderingData)
        {
            int kernel = debugCompute.FindKernel("FFTTestGraph");
            int kernel2 = debugCompute.FindKernel("IFFTTestGraph");
            if (kernel < 0)
            {
                Debug.LogError("FFTTestGraph kernel not found in debug compute shader");
                return;
            }
            RenderTexture extendRT = ImageProcessorManager.Instance.imageProcessing.CreatePowerOfTwoAlignedRT(tideRenderingData, tideRenderingData.activeRT, "FFTTest");
            tideRenderingData.cmd.SetComputeTextureParam(debugCompute, kernel, "_TargetRT", extendRT);
            //CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, debugCompute, extendRT, kernel, 8);
            tideRenderingData.SetScreenSpaceUtilitiesCSData(debugCompute, kernel);
            ImageProcessorManager.Instance.FFTProcessor.ComputeFFT(tideRenderingData, extendRT);

            tideRenderingData.cmd.SetComputeTextureParam(debugCompute, kernel2, "_TargetRT", extendRT);
            //CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, debugCompute, extendRT, kernel2, 8);
            tideRenderingData.SetScreenSpaceUtilitiesCSData(debugCompute, kernel2);
            ImageProcessorManager.Instance.FFTProcessor.ComputeIFFT(tideRenderingData, extendRT, true);

            ImageProcessorManager.Instance.imageProcessing.InverseZeroPadding(tideRenderingData, extendRT, tideRenderingData.targetRT);

        }

        private void WorldSpaceReconstructionTest(TideRenderingData tideRenderingData)
        {
            if (debugCompute == null)
                return;

            // Get kernel index for WorldSpaceReconstruction
            int kernel = debugCompute.FindKernel("WorldSpaceReconstruction");
            if (kernel < 0)
            {
                Debug.LogError("WorldSpaceReconstruction kernel not found in debug compute shader");
                return;
            }

            // Set compute shader data using the utility method
            tideRenderingData.SetScreenSpaceUtilitiesCSData(debugCompute, kernel);

            // Use CommandBufferHelper to dispatch compute shader with screen dimensions
            CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, debugCompute, tideRenderingData.targetRT, kernel, 8);
        }

        private void RayMarchSphereTest(TideRenderingData tideRenderingData)
        {
            if (debugCompute == null)
                return;

            int kernel = debugCompute.FindKernel("RayMarchSphere");
            if (kernel < 0)
            {
                Debug.LogError("RayMarchSphere kernel not found in debug compute shader");
                return;
            }

            tideRenderingData.SetScreenSpaceUtilitiesCSData(debugCompute, kernel);

            CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, debugCompute, tideRenderingData.targetRT, kernel, 8);
        }
        private void RayMarchOceanTest(TideRenderingData tideRenderingData)
        {
            if (debugCompute == null)
                return;
        }
        private void SpectrogramTest(TideRenderingData tideRenderingData)
        {
            if (debugCompute == null)
                return;
            if (spectrogramLength == null || spectrogramLength.Length < spectrogramCascadeCount)
            {
                Debug.LogError("spectrogramLength is not set");
                return;
            }
            if (spectrogramHeightLimit == null || spectrogramHeightLimit.Length < spectrogramCascadeCount)
            {
                Debug.LogError("spectrogramHeightLimit is not set");
                return;
            }
            tideRenderingData.cmd.BeginSample("FFT");

            ImageProcessorManager.Instance.SpectrogramGenerator.GetSpectrogramCascade(tideRenderingData, new SpectrogramCascadeData()
            {
				texSize = spectrogramTexSize,
                cascadeCount = spectrogramCascadeCount,
                frequencyScales = spectrogramLength,
				oceanDepth = spectrogramOceanDepth,
				fetch = spectrogramFetch,
				gammar = spectrogramGammar,
				scale = spectrogramScale,
				swellStrength = spectrogramSwellStrength,
				windSpeed = spectrogramWindSpeed,
				windSpreadScale = spectrogramWindSpreadScale,
				time = spectrogramUseRealtime ? Time.time : spectrogramTime,
				windDir = spectrogramWindDir,
				compScale = spectrogramCompScale,
            });
            ImageProcessorManager.Instance.SpectrogramGenerator.UpdateNextFrame(tideRenderingData);
            tideRenderingData.cmd.EndSample("FFT");
            int kernel = debugCompute.FindKernel("RayMarchOceanDemo");
            if (kernel < 0)
            {
                Debug.LogError("RayMarchSphere kernel not found in debug compute shader");
                return;
            }
            tideRenderingData.cmd.BeginSample("Rendering");
            tideRenderingData.cmd.SetComputeIntParam(debugCompute, "_TexSize", spectrogramTexSize); // tile�ֱ���
            // ==== ����ͼ ====
            tideRenderingData.cmd.SetComputeBufferParam(debugCompute, kernel, "_PosOffestTex_All", ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.posOffestTex_All);
            tideRenderingData.cmd.SetComputeTextureParam(debugCompute, kernel, "_NorOffestTex_All", ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.norOffestTex_All);
            tideRenderingData.cmd.SetComputeTextureParam(debugCompute, kernel, "_TargetRT", tideRenderingData.targetRT);
			tideRenderingData.cmd.SetComputeVectorArrayParam(debugCompute, "_OceanRTScale", CommandBufferHelper.ToFloat4Array(spectrogramLength.Select(value => spectrogramTexSize / value).ToArray(), 12));
            tideRenderingData.cmd.SetComputeVectorArrayParam(debugCompute, "_OceanHeightLimit", CommandBufferHelper.ToFloat4Array(spectrogramHeightLimit, 12));
            tideRenderingData.cmd.SetComputeVectorArrayParam(debugCompute, "_BufferOffests", CommandBufferHelper.ToFloat4Array(ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.bufferOffests, 12));
            tideRenderingData.cmd.SetComputeIntParam(debugCompute, "_CascadeCount", spectrogramCascadeCount);
            tideRenderingData.SetScreenSpaceUtilitiesCSData(debugCompute, kernel);

            CommandBufferHelper.DispatchCompute_RT(tideRenderingData.cmd, debugCompute, tideRenderingData.targetRT, kernel, 8);
            tideRenderingData.cmd.EndSample("Rendering");
        }
        #endregion

        private void OnGUI()
        {
            if (debugMode != DebugMode.Spectrogram || TideManager.Instance.OutputMode != TideManager.OutputType.Debug)
            {
                return;
            }

            const int buttonWidth = 220;
            const int buttonHeight = 30;
            const int margin = 10;

            if (!isRecordingSpectrogramMax)
            {
                if (GUI.Button(new Rect(margin, margin, buttonWidth, buttonHeight), "Record Spectrogram MaxY (5s)"))
                {
                    isRecordingSpectrogramMax = true;
                    spectrogramMaxRecordCoroutine = StartCoroutine(RecordSpectrogramMaxYCoroutine());
                }
            }
            else
            {
                GUI.Label(new Rect(margin, margin, buttonWidth, buttonHeight), "Recording Spectrogram MaxY...");
            }

            if (!string.IsNullOrEmpty(lastSpectrogramMaxResultText))
            {
                int labelHeight = 60;
                var labelRect = new Rect(margin, margin + buttonHeight + 5, Screen.width - margin * 2, labelHeight);
                GUI.Label(labelRect, $"Last Spectrogram MaxY per-layer: {lastSpectrogramMaxResultText}");

                if (lastSpectrogramMaxArray != null && lastSpectrogramMaxArray.Length > 0)
                {
                    var copyBtnY = margin + buttonHeight + 5 + labelHeight + 5;
                    if (GUI.Button(new Rect(margin, copyBtnY, buttonWidth, buttonHeight), "Copy to spectrogramHeightLimit"))
                    {
                        spectrogramHeightLimit = (float[])lastSpectrogramMaxArray.Clone();
                        Debug.Log("Copied result to spectrogramHeightLimit.");
                        // Hide the copy button after successful copy
                        lastSpectrogramMaxArray = null;
                    }

                    // New button: Copy as cumulative sum to spectrogramHeightLimit
                    var copyCumulativeBtnY = copyBtnY + buttonHeight + 5;
                    if (GUI.Button(new Rect(margin, copyCumulativeBtnY, buttonWidth, buttonHeight), "Copy (Cumulative Sum) to spectrogramHeightLimit"))
                    {
                        if (lastSpectrogramMaxArray != null)
                        {
                            float[] cumulative = new float[lastSpectrogramMaxArray.Length];
                            float sum = 0f;
                            // Cumulative sum from current index to end
                            for (int i = 0; i < lastSpectrogramMaxArray.Length; i++)
                            {
                                sum = 0f;
                                for (int j = i; j < lastSpectrogramMaxArray.Length; j++)
                                {
                                    sum += lastSpectrogramMaxArray[j];
                                }
                                cumulative[i] = sum;
                            }
                            spectrogramHeightLimit = cumulative;
                            Debug.Log("Copied cumulative sum result to spectrogramHeightLimit.");
                            // Hide the copy button after successful copy
                            lastSpectrogramMaxArray = null;
                        }
                    }
                }
            }
        }

        private IEnumerator RecordSpectrogramMaxYCoroutine()
        {
            float recordDurationSeconds = 5f;
            float endTime = Time.time + recordDurationSeconds;

            float[] runningLayerMax = null;

            while (Time.time < endTime)
            {
                var cascade = ImageProcessorManager.Instance?.SpectrogramGenerator?.spectrogramCascade;
                if (cascade == null)
                {
                    yield return null;
                    continue;
                }

                float[] currentFrameLayerMax = cascade.GetMaxYPerLayerSync();

                if (currentFrameLayerMax != null && currentFrameLayerMax.Length > 0)
                {
                    if (runningLayerMax == null || runningLayerMax.Length != currentFrameLayerMax.Length)
                    {
                        runningLayerMax = (float[])currentFrameLayerMax.Clone();
                    }
                    else
                    {
                        for (int i = 0; i < runningLayerMax.Length; i++)
                        {
                            if (currentFrameLayerMax[i] > runningLayerMax[i])
                            {
                                runningLayerMax[i] = currentFrameLayerMax[i];
                            }
                        }
                    }

                    string arrayString = "[" + string.Join(", ", runningLayerMax.Select(v => v.ToString("F6"))) + "]";
                    Debug.Log($"Spectrogram MaxY per-layer (running): {arrayString}");
                }

                yield return null;
            }

            // Persist final result for OnGUI label
            if (runningLayerMax != null && runningLayerMax.Length > 0)
            {
                lastSpectrogramMaxResultText = "[" + string.Join(", ", runningLayerMax.Select(v => v.ToString("F6"))) + "]";
                lastSpectrogramMaxArray = (float[])runningLayerMax.Clone();
                Debug.Log($"Spectrogram MaxY per-layer (final 5s): {lastSpectrogramMaxResultText}");
            }

            isRecordingSpectrogramMax = false;
            spectrogramMaxRecordCoroutine = null;
        }
    }
}