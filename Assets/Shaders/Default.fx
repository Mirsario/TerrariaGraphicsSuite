texture2D MainTexture;
sampler MainTextureSampler : register(s0) = sampler_state {
    Texture = MainTexture;
};

float4x4 MatrixTransform : register(vs, c0);

void DefaultVertexShader(
    inout float4 color : COLOR0,
    inout float2 texCoord : TEXCOORD0,
    inout float4 position : SV_Position
)
{
    position = mul(position, MatrixTransform);
}

float4 DefaultFragmentShader(
    float4 color : COLOR0,
    float2 texCoord : TEXCOORD0
) : SV_Target0
{
    return tex2D(MainTextureSampler, texCoord) * color;
}

technique SpriteBatch {
    pass {
        VertexShader = compile vs_2_0 DefaultVertexShader();
        PixelShader  = compile ps_2_0 DefaultFragmentShader();
    }
}