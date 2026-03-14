using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace TerrariaGraphicsSuite.Utilities;

internal record struct SpriteBatchArgs
(
    SpriteSortMode SortMode,
    BlendState BlendState,
    SamplerState SamplerState,
    DepthStencilState DepthStencilState,
    RasterizerState RasterizerState,
    Effect? Effect,
    Matrix Matrix
);

internal static class SpriteBatchUtils
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "sortMode")]
    public extern static ref readonly SpriteSortMode GetSortMode(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "blendState")]
    public extern static ref readonly BlendState GetBlendState(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "samplerState")]
    public extern static ref readonly SamplerState GetSamplerState(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "depthStencilState")]
    public extern static ref readonly DepthStencilState GetDepthStencilState(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "rasterizerState")]
    public extern static ref readonly RasterizerState GetRasterizerState(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "customEffect")]
    public extern static ref readonly Effect? GetCustomEffect(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "spriteEffect")]
    public extern static ref readonly Effect GetDefaultEffect(this SpriteBatch sb);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "transformMatrix")]
    public extern static ref readonly Matrix GetMatrix(this SpriteBatch sb);

    public static void Begin(this SpriteBatch sb, in SpriteBatchArgs args)
    {
        sb.Begin(args.SortMode, args.BlendState, args.SamplerState, args.DepthStencilState, args.RasterizerState, args.Effect, args.Matrix);
    }
    public static SpriteBatchArgs GetArguments(this SpriteBatch sb)
    {
        return new()
        {
            SortMode = sb.GetSortMode(),
            BlendState = sb.GetBlendState(),
            SamplerState = sb.GetSamplerState(),
            DepthStencilState = sb.GetDepthStencilState(),
            RasterizerState = sb.GetRasterizerState(),
            Effect = sb.GetCustomEffect(),
            Matrix = sb.GetMatrix()
        };
    }
}

internal static class GraphicsExtensions
{
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "GLDevice")]
    public extern static ref isize GetHandle(this GraphicsDevice instance);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "glEffect")]
    public extern static ref isize GetHandle(this Effect instance);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "stateChangesPtr")]
    public extern static ref isize GetStateChangesHandle(this Effect instance);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "texture")]
    public extern static ref isize GetHandle(this Texture instance);
}
