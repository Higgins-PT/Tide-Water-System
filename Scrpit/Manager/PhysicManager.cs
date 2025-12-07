using TideWaterSystem;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public class PhysicManager : TideSingleton<PhysicManager>
{
    private NativeArray<Vector4> dispData = new NativeArray<Vector4>();
    public void Update()
    {
        if (ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade != null)
        {
            ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade
                .RequestPosOffestReadback((inputData) =>
                {
                    if (inputData.IsCreated)
                    {
                        if (dispData.IsCreated) dispData.Dispose();
                        dispData = new NativeArray<Vector4>(inputData.Length, Allocator.Persistent);
                        dispData.CopyFrom(inputData);
                    }
                });

        }

    }
    private float OceanDefaultHeight
    {
        get
        {
            return 0;
        }
    }
    private Vector2 Vec3to2(Vector3 worldPos){
        return new Vector2(worldPos.x, worldPos.z);
    }
    private float frac(float x){
        return x - Mathf.Floor(x);
    }
    private int2 floor(float2 x)
    {
        return new int2((int)x.x, (int)x.y);
    }
    private int2 GetOceanTextureIndex(Vector3 worldPos, float texLength)
    {
        float2 uv = Vec3to2(worldPos) / texLength;
        uv = new Vector2(frac(uv.x), frac(uv.y));
        return floor(uv * ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.texSize);
    }

    private int GetLinearIndex(int2 index, int level)
    {
        return index.x + index.y * ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.texSize + level * ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.texSize * ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.texSize;
    }
    public float GetHeight(Vector3 worldPos)
    {
        float height = OceanDefaultHeight;
        if (dispData.IsCreated)
        {
            int cascadeCount = RenderingManager.Instance.enableExtremelyLongWaves ? ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.cascadeCount - 1 : ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.cascadeCount;
            for (int i = 0; i < cascadeCount; i++)
            {
                int2 index = GetOceanTextureIndex(worldPos, ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.frequencyScales[i]);
                height += dispData[GetLinearIndex(index, i)].y;
            }
        }
        else
        {
            height = OceanDefaultHeight;
        }
        return height;
    }
    public float GetHeight(Vector3 worldPos, int level)
    {
        float height = OceanDefaultHeight;
        if (dispData.IsCreated)
        {
            int2 index = GetOceanTextureIndex(worldPos, ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.frequencyScales[level]);
            height += dispData[GetLinearIndex(index, level)].y;
        }
        else
        {
            height = OceanDefaultHeight;
        }
        return height;
    }
    public Vector4 GetDispData(Vector3 worldPos, int level)
    {
        Vector4 disp = Vector4.zero;
        if (dispData.IsCreated)
        {
            int2 index = GetOceanTextureIndex(worldPos, ImageProcessorManager.Instance.SpectrogramGenerator.spectrogramCascade.frequencyScales[level]);
            disp = dispData[GetLinearIndex(index, level)];
        }
        return disp;
    }
}
