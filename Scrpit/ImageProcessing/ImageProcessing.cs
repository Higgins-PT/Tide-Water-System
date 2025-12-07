using UnityEngine;
using UnityEngine.Rendering;

namespace TideWaterSystem
{
    public class ImageProcessing : MonoBehaviour
    {

        public void ZeroPadding(TideRenderingData tideRenderingData,
                                       RenderTexture source,
                                       RenderTexture target)
        {
            if (source == null || target == null)
            {
                Debug.LogError("ZeroPadding source or target is null");
                return;
            }

            ComputeShader cs = ResourceManager.Instance.ZeroPaddingCompute;
            int kernel = cs.FindKernel("ZeroPad");
            CommandBuffer cmd = tideRenderingData.cmd;
            cmd.SetComputeIntParams(cs, "_SrcSize", new[] { source.width, source.height });
            cmd.SetComputeTextureParam(cs, kernel, "_InputTex", source); 
            cmd.SetComputeTextureParam(cs, kernel, "_OutputTex", target); 

            int groupsX = (target.width + 7) >> 3;
            int groupsY = (target.height + 7) >> 3;
            cmd.DispatchCompute(cs, kernel, groupsX, groupsY, 1);
        }
        public void InverseZeroPadding(TideRenderingData tideRenderingData,
                                     RenderTexture source,
                                     RenderTexture target)
        {
            if (source == null || target == null)
            {
                Debug.LogError("InverseZeroPadding source or target is null");
                return;
            }

            ComputeShader cs = ResourceManager.Instance.ZeroPaddingCompute;
            int kernel = cs.FindKernel("InverseZeroPad");
            CommandBuffer cmd = tideRenderingData.cmd;
            cmd.SetComputeIntParams(cs, "_DstSize", new[] { target.width, target.height });
            cmd.SetComputeTextureParam(cs, kernel, "_InputTex", source); 
            cmd.SetComputeTextureParam(cs, kernel, "_OutputTex", target); 

            int groupsX = (target.width + 7) >> 3;
            int groupsY = (target.height + 7) >> 3;
            cmd.DispatchCompute(cs, kernel, groupsX, groupsY, 1);
        }

        /// <summary>
        /// Creates a power-of-two aligned version of the input RenderTexture with zero padding
        /// </summary>
        /// <param name="tideRenderingData">Rendering data for command buffer</param>
        /// <param name="source">Input RenderTexture</param>
        /// <param name="key">Key for GPUResourceManager to request the aligned RT</param>
        /// <returns>Power-of-two aligned RenderTexture with zero padding</returns>
        public RenderTexture CreatePowerOfTwoAlignedRT(TideRenderingData tideRenderingData, RenderTexture source, string key)
        {
            if (source == null)
            {
                Debug.LogError("CreatePowerOfTwoAlignedRT: source is null");
                return null;
            }

            int alignedWidth = NextPowerOfTwo(source.width);
            int alignedHeight = NextPowerOfTwo(source.height);
            int alignedSize = Mathf.Max(alignedWidth, alignedHeight);
            RenderTexture alignedRT = GPUResourceManager.Instance.GetAdjustableRT(
                key,
                alignedSize,
                alignedSize,
                source.format,
                source.wrapMode,
                source.filterMode,
                source.useMipMap,
                source.autoGenerateMips,
                true,
                0
            );
            ZeroPadding(tideRenderingData, source, alignedRT);

            return alignedRT;
        }

        /// <summary>
        /// Calculates the next power of two for a given number
        /// </summary>
        /// <param name="n">Input number</param>
        /// <returns>Next power of two</returns>
        private int NextPowerOfTwo(int n)
        {
            if (n <= 0) return 1;
            
            n--;
            n |= n >> 1;
            n |= n >> 2;
            n |= n >> 4;
            n |= n >> 8;
            n |= n >> 16;
            return n + 1;
        }
    }
}