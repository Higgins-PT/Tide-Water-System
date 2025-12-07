using System;
using UnityEngine;
[Serializable]
public class OceanConfig
{
    public int oceanCascadeCount = 1;
    public float[] oceanLength;
    public float[] oceanHeightLimit;

    public int oceanTexSize = 256;
    public float oceanDepth = 20f;
    public float oceanFetch = 300000f;
    public float oceanWindSpeed = 40f;
    public float oceanScale = 0.2f;
    public float oceanSwellStrength = 0.7f;
    public float oceanWindDir = -29.81f;
    public float oceanWindSpreadScale = 1f;
}
