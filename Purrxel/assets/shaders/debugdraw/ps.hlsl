struct PS_INPUT
{
    float4 position : SV_POSITION;
    float4 color : COLOR0;
    float2 tex : TEXCOORD0;
};

float4 main(PS_INPUT pixel) : SV_TARGET
{
    return pixel.color;
}
