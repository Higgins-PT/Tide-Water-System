
using UnityEngine;
namespace TideWaterSystem
{
    public class TideManager : TideSingleton<TideManager>
    {
        public enum OutputType
        {
            Release = 0,
            Debug = 1
        }
        [SerializeField] private OutputType _outputMode = OutputType.Release;

        public OutputType OutputMode
        {
            get => _outputMode;
            set => _outputMode = value;
        }


        public void ExecuteRendering(TideRenderingData tideRenderingData)
        {
            if(OutputMode == OutputType.Release)
            {
                RenderingManager.Instance.RenderingOcean(tideRenderingData);

            }
            else
            {
                DebugManager.Instance.ExecuteDebugRender(tideRenderingData);
            }
        }
    }

}