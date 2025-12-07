using TideWaterSystem;
using UnityEngine;
using static TideWaterSystem.RenderingManager;

public class SkyBoxManager : TideSingleton<SkyBoxManager>
{
    public Cubemap cubemap;
    public int cubemapSize = 1024;
    public bool updateSkyBox = false;
    private bool requestUpdateSkyBox = false;
    private Camera cam;
    private GameObject camGameObject;
    void RenderSkyBoxToCube()
    {
        if (cam == null)
        {
            camGameObject = new GameObject("CubeCamera");
            cam = camGameObject.AddComponent<Camera>();
            cam.enabled = false;
            camGameObject.hideFlags = HideFlags.HideAndDontSave;
            cam.transform.position = transform.position;
            cam.transform.rotation = Quaternion.identity;
            cam.cullingMask = 0;
        }

        if (cubemap == null)
        {
            cubemap = new Cubemap(cubemapSize, TextureFormat.RGBAFloat, false);
        }

        bool success = cam.RenderToCubemap(cubemap);
        if (!success)
        {
            Debug.LogError("‰÷»æ ß∞‹");
        }

    }
    void Start()
    {
        Invoke(nameof(RenderSkyBoxToCube), 0.1f);
        RenderingManager.Instance.OnMainLightTransformChanged += MainLightChange;
    }

    void MainLightChange(Light light, LightTransformSnapshot prevT, LightTransformSnapshot currT)
    {
        RequestUpdateSkyBox();
    }
    public override void DestroySystem()
    {
        DestroyImmediate(camGameObject);
    }
    private void Update()
    {
        if (updateSkyBox || requestUpdateSkyBox)
        {
            requestUpdateSkyBox = false;
            RenderSkyBoxToCube();
        }
    }
    public void RequestUpdateSkyBox()
    {
        requestUpdateSkyBox = true;
    }
}
