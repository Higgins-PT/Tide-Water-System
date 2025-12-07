using UnityEngine;
using UnityEditor;
namespace TideWaterSystem
{

    public class ResourceManager : TideSingleton<ResourceManager>
    {
        #region CS
        public ComputeShader FFTCompute;
        public ComputeShader IFFTCompute;
        public ComputeShader ZeroPaddingCompute;
        public ComputeShader phillipsCompute;
        public ComputeShader oceanRendererCompute;
        public ComputeShader volumeLight;
        #endregion
        public Material shadowMat;
        #region Texture
        public Texture noiseTex_Gaussian_256;
        #endregion

    }
}