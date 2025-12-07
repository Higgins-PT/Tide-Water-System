#ifndef SCREENSPACEUTILITIES
#define SCREENSPACEUTILITIES

TextureCube<float4> _EnvironmentCube;
SamplerState sampler_EnvironmentCube;

float4x4 _ProjectionMatrix;
float4x4 _ViewMatrix;
float4x4 _ProjectionMatrixInverse;
float4x4 _ViewMatrixInverse;
float4 _ZBufferParams;
float3 _CameraPosition;
float _FarClipPlane;
float _NearClipPlane;
float _NoiseSize_X;
float _NoiseSize_Y;

Texture2D<float4> _NoiseTex;
Texture2D<float4> _GbufferDepthTexture;
Texture2D<float4> _GbufferNormalTexture;
Texture2D<float4> _GbufferActiveTexture;
int2 _GbufferActiveRTSize;

float3 _CenterPosition;
float3 _CameraDirection;
float _TimeSeed;

//-------------------------------------------------------------------------------------------------------------------------------------------
//                                                             FUNCTION DOCUMENTATION
//-------------------------------------------------------------------------------------------------------------------------------------------
/*
ScreenSpaceUtilities.hlsl - Public Function Documentation

This file contains utility functions for screen space operations and ray tracing in the Tide Water System.

PUBLIC FUNCTIONS:

1. SampleEnvironment(float3 direction)
   - Samples the environment cube map in the given direction
   - Parameters: direction - normalized world space direction vector
   - Returns: float4 - sampled environment color

2. LinearEyeDepth(float z)
   - Converts depth buffer value to linear eye depth
   - Parameters: z - depth buffer value (0-1)
   - Returns: float - linear eye depth in world units

3. ScreenToRay(float2 screenPos, float2 screenSize, float4x4 inverseProjectionMatrix, float4x4 inverseViewMatrix)
   - Converts screen coordinates to world space ray
   - Parameters: 
     * screenPos - screen pixel coordinates
     * screenSize - screen dimensions
     * inverseProjectionMatrix - inverse projection matrix
     * inverseViewMatrix - inverse view matrix
   - Returns: Ray struct with origin and direction

4. UVToWorld(float2 uv, float depth)
   - Converts UV coordinates and depth to world space position
   - Parameters: uv - texture coordinates (0-1), depth - linear depth
   - Returns: float3 - world space position

5. GetGBuffer(int2 index, inout float3 pos, inout float depth, inout float3 normal)
   - Retrieves position, depth, and normal from G-buffer at given pixel index
   - Parameters: index - pixel coordinates, pos/depth/normal - output parameters
   - Returns: void (modifies input parameters)

6. GetGBuffer(int2 index, inout float3 pos, inout float3 normal)
   - Retrieves position and normal from G-buffer at given pixel index
   - Parameters: index - pixel coordinates, pos/normal - output parameters
   - Returns: void (modifies input parameters)

7. GetGBuffer(int2 index, inout float3 pos)
   - Retrieves only position from G-buffer at given pixel index
   - Parameters: index - pixel coordinates, pos - output parameter
   - Returns: void (modifies input parameter)

STRUCTURES:
- Ray: Contains origin (float3) and direction (float3) for ray tracing operations

MACROS:
- PERSIST_PRE, PERSIST_INIT, PERSIST_POP, PERSIST_CHECK: Wave intrinsics for persistent thread management
- PERSIST_BATCH_SIZE: Batch size for persistent threads (64)
- GROUP_THREADS: Number of threads per group (64)
*/

//-------------------------------------------------------------------------------------------------------------------------------------------
//                                                             
//-------------------------------------------------------------------------------------------------------------------------------------------
inline float4 SampleEnvironment(float3 direction)
{
    return _EnvironmentCube.SampleLevel(sampler_EnvironmentCube, normalize(direction), 0);
}
struct Ray
{
    float3 origin;
    float3 direction;
};
inline float LinearEyeDepth(float z)
{
    return 1.0 / (_ZBufferParams.z * z + _ZBufferParams.w);
}

inline Ray ScreenToRay(
    float2 screenPos, float2 screenSize,
    float4x4 invProj, float4x4 invView)
{

    float2 ndc;
    ndc.x = (screenPos.x / screenSize.x) * 2.0 - 1.0;
    ndc.y = (screenPos.y / screenSize.y) * 2.0 - 1.0;

    float4 clipNear = float4(ndc, 0, 1.0);
    float4 clipFar = float4(ndc, 1, 1.0);

    float4 viewNear = mul(invProj, clipNear);
    float4 viewFar = mul(invProj, clipFar);
    viewNear /= viewNear.w;
    viewFar /= viewFar.w;

    float4 worldNear4 = mul(invView, viewNear);
    float4 worldFar4 = mul(invView, viewFar);

    Ray r;
    r.origin = worldNear4.xyz;
    r.direction = normalize(worldFar4.xyz - worldNear4.xyz);
    return r;

}

float3 UVToWorld(float2 uv, float depth)
{
    float2 p11_22 = float2(_ProjectionMatrix._11, _ProjectionMatrix._22);
    float3 vpos = float3((uv * 2 - 1) / p11_22, -1) * depth;
    float4 wposVP = mul(_ViewMatrixInverse, float4(vpos, 1));
    return wposVP.xyz;
}
float WorldPosToLinearDepth(float3 pos)
{
    float4 viewPos = mul(_ViewMatrix, float4(pos, 1));
    return -viewPos.z;
}

void GetGBuffer(int2 index, inout float3 pos, inout float depth, inout float3 normal)
{
    depth = LinearEyeDepth(_GbufferDepthTexture[index].x);
    pos = UVToWorld((float2) index / (float2) _GbufferActiveRTSize, depth);
    normal = _GbufferNormalTexture[index].xyz;
}
void GetGBuffer(int2 index, inout float3 pos, inout float3 normal)
{
    float depth = LinearEyeDepth(_GbufferDepthTexture[index].x);
    pos = UVToWorld((float2) index / (float2) _GbufferActiveRTSize, depth);
    normal = _GbufferNormalTexture[index].xyz;
}
void GetGBuffer(int2 index, inout float3 pos)
{
    float depth = LinearEyeDepth(_GbufferDepthTexture[index].x);
    pos = UVToWorld((float2) index / (float2) _GbufferActiveRTSize, depth);
}


//WaveIntrinsics    
uint _TotalRays;
RWStructuredBuffer<int> _GlobalCounter;
#define PERSIST_BATCH_SIZE 64
#define GROUP_THREADS 64

groupshared int localStart;
groupshared int popIdx;
groupshared uint exitFlag;
//must use uint3 gtID : SV_GroupThreadID
#define PERSIST_PRE(gtID) \
    if (gtID.x == 0) \
        localStart = 0; \
        popIdx     = 0; \
        exitFlag = 0; \
    GroupMemoryBarrierWithGroupSync(); \
    bool shouldExitLocal = false;
    int safeValue = 0;
#define PERSIST_INIT(gtID) \
    if (gtID.x == 0) { \
       int oldValue; \
       InterlockedAdd(_GlobalCounter[0], PERSIST_BATCH_SIZE, oldValue); \
       localStart = oldValue; \
       popIdx     = 0; \
    } \
    GroupMemoryBarrierWithGroupSync(); \
    safeValue++;

#define PERSIST_POP(pixelCoord) \
    int _ps_idx = 0; \
    InterlockedAdd(popIdx, 1, _ps_idx); \
    int rayIdxVarRaw = localStart + _ps_idx; \
    int rayIdxVar = clamp(rayIdxVarRaw, localStart, localStart + PERSIST_BATCH_SIZE); \
    int2 pixelCoord = int2((uint)rayIdxVar % (uint)_ScreenWidth, (uint)rayIdxVar / (uint)_ScreenWidth);
#define PERSIST_CHECK(gtID) \
    if(rayIdxVarRaw > (int)_TotalRays || safeValue > 1000000){ \
       shouldExitLocal = true; \
    } \
    if (gtID.x == 0) { \
        exitFlag = 0; \
    } \
    GroupMemoryBarrierWithGroupSync(); \
    if (shouldExitLocal) { \
        uint oldValue; \
        InterlockedOr(exitFlag, 1, oldValue); \
    } \
    GroupMemoryBarrierWithGroupSync(); \
    if (exitFlag != 0) { \
        GroupMemoryBarrierWithGroupSync(); \
        break; \
    }
/*
PERSIST_PRE(gtID)
while (true) {  
    PERSIST_INIT(gtID);
    PERSIST_POP(index);
        // —— RayTrace ——  
    PERSIST_CHECK(gtID)
}

*/
#endif 