sampler2D Base : register(s0);
sampler2D Mark : register(s1);
sampler2D Lamps : register(s2);
sampler2D Light : register(s3);
float4 Power : register(c0);
float3 Second : register(c1);
float3 Third : register(c2);

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float3 base = tex2D(Base, uv).rgb;
    float3 mark = tex2D(Mark, uv).rgb;
    float3 light = tex2D(Light, uv).rgb;
    float3 lamp = tex2D(Lamps, mark.gb).rgb;
    float3 first = tex2D(Lamps, float2((uv.y - Power.z) * Power.w, 0.89)).rgb;
    light *= light;
    light *= light;
    mark.r *= mark.r;
    float3 sum = lamp * lamp * (mark.r * mark.r * Power.x) + first * first * (light.r * Power.y) + Second * light.g + Third * light.b;
    return float4(sqrt(1 - (1 - base * base) * exp(-sum)), 1);
}
