
using UnityEngine;
namespace TideWaterSystem
{
    public class ImageProcessorManager : TideSingleton<ImageProcessorManager>
    {
        public readonly SpectrogramGenerator SpectrogramGenerator = new();
        public readonly FFTProcessor FFTProcessor = new();
        public readonly ImageProcessing imageProcessing = new();
    }
}