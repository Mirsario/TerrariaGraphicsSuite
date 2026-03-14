using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using TerrariaGraphicsSuite.Core.Batching;
using TerrariaGraphicsSuite.Utilities;
using BitOperations = System.Numerics.BitOperations;
using Vertex = Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;

namespace TerrariaGraphicsSuite.Common.Rendering;

/// <summary> Data recorded from stolen draw calls. </summary>
internal struct DrawCall {
    public static readonly i32 Size = Marshal.SizeOf(typeof(DrawCall));

    // public isize ShaderHandle;
    // public isize ShaderChangesHandle;
    public Effect Shader;
    public isize TextureHandle;
    public i32 VertexStart;
    public i32 VertexCount;
}

/// <summary> Copy of shader and texture handles, used for quick equality checks. </summary>
internal record struct ComparedHandles {
    // public isize ShaderHandle;
    public Effect Shader;
    public isize TextureHandle;

    public ComparedHandles(in SpriteEntry entry) {
        // ShaderHandle = entry.ShaderHandle;
        Shader = entry.Shader;
        TextureHandle = entry.TextureHandle;
    }
}

/// <summary> Central rendering system. </summary>
internal sealed unsafe class Rendering : ModSystem {
    private const i32 MaxSprites = u16.MaxValue / 6;
    private const i32 MaxVertices = MaxSprites * 4;
    private const i32 MaxIndices = MaxSprites * 6;

    private static readonly Vertex[] vertexCache = new Vertex[MaxVertices];
    private static DrawCall[] drawCallCache = [];
    private static GraphicsDevice device = null!;

    private static isize deviceHandle;
    // private static Effect? defaultEffect;
    private static IndexBuffer? staticIndexBuffer;
    private static DynamicVertexBuffer? vertexBuffer;
    private static SpriteEntry[] renderBuffer = [];

    public override void OnModLoad() {
        if (!Program.IsMainThread) {
            Main.QueueMainThreadAction(OnModLoad);
            return;
        }

        device = Main.graphics.GraphicsDevice;
        deviceHandle = device.GetHandle();

        InitEffects();
        InitBuffers();

        On_Main.Draw_Inner += OnDrawInner;
        On_Main.DrawMenu += OnDrawMenu;
    }

    private static void InitEffects() {
        // defaultEffect = GraphicsMod.Instance.Assets.Request<Effect>("Assets/Shaders/Default", AssetRequestMode.ImmediateLoad).Value;
    }
    private static void InitBuffers() {
        // Vertex buffer.
        vertexBuffer = new DynamicVertexBuffer(
            device,
            typeof(Vertex),
            u16.MaxValue,
            BufferUsage.WriteOnly
        );

        // Index buffer.
        i32 length = u16.MaxValue;
        u16[] indices = new u16[length];

        for (i32 index = 0, vertexId = 0; index < MaxIndices - 6; index += 6, vertexId += 4) {
            indices[index + 0] = (u16)(vertexId + 0);
            indices[index + 1] = (u16)(vertexId + 1);
            indices[index + 2] = (u16)(vertexId + 2);
            indices[index + 3] = (u16)(vertexId + 3);
            indices[index + 4] = (u16)(vertexId + 2);
            indices[index + 5] = (u16)(vertexId + 1);
        }

        staticIndexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, length, BufferUsage.WriteOnly);
        staticIndexBuffer.SetData(indices);
    }

    private static void OnDrawInner(On_Main.orig_Draw_Inner orig, Main self, GameTime gameTime) {
        if (Main.keyState.IsKeyDown(Keys.NumPad1)) {
            WrapDrawing(() => orig(self, gameTime));
            return;
        }
        
        orig(self, gameTime);
    }
    
    private static void OnDrawMenu(On_Main.orig_DrawMenu orig, Main self, GameTime gameTime) {
        if (Main.keyState.IsKeyDown(Keys.NumPad3)) {
            WrapDrawing(() => orig(self, gameTime));
            return;
        }

        orig(self, gameTime);
    }

    private static void WrapDrawing(Action action) {
        // Invoke the game's rendering, steal all draw calls.
        ReadOnlySpan<SpriteEntry> batchSprites;
        using (var batch = SuperBatching.Record()) {
            action();
            batchSprites = batch.GetSprites();
        }

        // Ensure that the render buffer has enough space to hold all the captured entries.
        Array.Resize(ref renderBuffer, Math.Max(renderBuffer.Length, (i32)BitOperations.RoundUpToPowerOf2((u32)batchSprites.Length)));
        // Copy captured entries into the render buffer.
        var renderEntries = renderBuffer.AsSpan(0, batchSprites.Length);
        batchSprites.CopyTo(renderEntries);

        PrepareForRendering();
        SortRenderEntries(renderEntries);

        var drawCallCount = (i32)CalculateDrawCallCount(renderEntries);
        Array.Resize(ref drawCallCache, Math.Max(drawCallCache.Length, (i32)BitOperations.RoundUpToPowerOf2((u32)drawCallCount)));
        var drawCalls = drawCallCache.AsSpan(0, drawCallCount);

        PopulateDrawCalls(renderEntries, drawCalls);

        if (!Main.keyState.IsKeyDown(Keys.NumPad2)) {
            RenderVertices(drawCalls);
        }
    }

    private static void PrepareForRendering() {
        device.SetVertexBuffer(vertexBuffer);
        device.Indices = staticIndexBuffer;
    }

    /// <summary> Calculates the amount of draw calls that will have to be done to render the given render entry slice. </summary>
    private static i32 CalculateDrawCallCount(ReadOnlySpan<SpriteEntry> renderEntries) {
        var lastHandles = (ComparedHandles)default;
        var drawCallsNeeded = (i32)0;

        for (i32 i = 0; i < renderEntries.Length; i++) {
            var handles = new ComparedHandles(in renderEntries[i]);
            drawCallsNeeded += handles != lastHandles ? 1 : 0;
            lastHandles = handles;
        }

        return drawCallsNeeded;
    }

    private static void PopulateDrawCalls(ReadOnlySpan<SpriteEntry> renderEntries, Span<DrawCall> drawCalls) {
        var lastHandles = (ComparedHandles)default;
        var drawCallIndex = (i32)0;
        var vertexStart = (i32)0;
        var vertexSlice = (Span<Vertex>)vertexCache;
        ref DrawCall drawCall = ref Unsafe.NullRef<DrawCall>();
        
        for (i32 entryIndex = 0, vertexId = 0; entryIndex < renderEntries.Length; entryIndex++, vertexId += 4) {
            ref readonly var entry = ref renderEntries[entryIndex];
            var handles = new ComparedHandles(in renderEntries[entryIndex]);

            if ((handles != lastHandles) | entryIndex == 0) {
                if (entryIndex != 0) {
                    // Finish writing the last draw call.
                    drawCall.VertexCount = entryIndex - vertexStart;
                    // Advance onto writing a new draw call.
                    vertexStart += drawCall.VertexCount;
                    drawCallIndex++;
                }

                drawCall = ref drawCalls[drawCallIndex];
                drawCall.Shader = entry.Shader;
                // drawCall.ShaderHandle = entry.ShaderHandle;
                // drawCall.ShaderChangesHandle = entry.ShaderChangesHandle;
                drawCall.TextureHandle = entry.TextureHandle;
                drawCall.VertexStart = vertexStart;
                drawCall.VertexCount = 0;
                drawCalls[drawCallIndex] = drawCall;

                lastHandles = handles;
            }

            var src = (Vector4)entry.Source;
            var dst = (Vector4)entry.Destination;
            var color = (Color)entry.Color;
            var depth = (f32)entry.Depth;

            vertexCache[vertexId + 0] = new(new(dst.X, dst.Y, depth), color, new(src.X, src.Y));
            vertexCache[vertexId + 1] = new(new(dst.Z, dst.Y, depth), color, new(src.Z, src.Y));
            vertexCache[vertexId + 2] = new(new(dst.X, dst.W, depth), color, new(src.X, src.W));
            vertexCache[vertexId + 3] = new(new(dst.Z, dst.W, depth), color, new(src.Z, src.W));
        }
    }
    //    private static void FillVertexData(ReadOnlySpan<SpriteEntry> renderEntries, i32 numDrawCalls, DrawCall* drawCalls) {
    //        for (i32 entryIndex = 0, vertexId = 0; entryIndex < renderEntries.Length; entryIndex++, vertexId += 4) {
    //            ref readonly var entry = ref renderEntries[entryIndex];
    //        }
    //    }

    private static void RenderVertices(ReadOnlySpan<DrawCall> drawCalls) {
        for (i32 drawIdx = 0; drawIdx < drawCalls.Length; drawIdx++) {
            ref readonly var drawCall = ref drawCalls[drawIdx];

            // FNA3D.FNA3D_ApplyEffect(deviceHandle, drawCall.ShaderHandle, 0, drawCall.ShaderChangesHandle);

            foreach (var pass in drawCall.Shader.CurrentTechnique.Passes) {
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, drawCall.VertexStart, drawCall.VertexCount, 0, drawCall.VertexCount / 3);
            }
        }
    }

    /// <summary> Sorts render entries by shaders, textures, and other factors. </summary>
    private static void SortRenderEntries(Span<SpriteEntry> entries) {
        static i32 Ordering(SpriteEntry a, SpriteEntry b) {
            // bool comparison = a.ShaderHandle <= b.ShaderHandle && a.TextureHandle <= b.TextureHandle;
            bool comparison = a.Shader.GetHashCode() <= b.Shader.GetHashCode() && a.TextureHandle <= b.TextureHandle;

            return comparison ? 1 : -1;
        }

        entries.Sort(Ordering);
    }
}
