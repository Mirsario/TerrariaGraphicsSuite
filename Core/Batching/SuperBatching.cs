using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using Terraria.ModLoader;
using TerrariaGraphicsSuite.Core.Logging;
using TerrariaGraphicsSuite.Utilities;
using BitOperations = System.Numerics.BitOperations;
using Impl = TerrariaGraphicsSuite.Core.Batching.SuperBatchingImpl;

//#pragma warning disable CS8500 // This takes the address of, gets the size of, or declares a pointer to a managed type

namespace TerrariaGraphicsSuite.Core.Batching;

[StructLayout(LayoutKind.Sequential, Size = 96)]
public struct SpriteEntry {
    public Effect Shader;
    // public isize ShaderHandle;
    // public isize ShaderChangesHandle;
    public isize TextureHandle;
    public f32 Depth;
    public f32 RotationSin;
    public f32 RotationCos;
    public Color Color;
    public Vector4 Source;
    public Vector4 Destination;
    public Vector2 Origin;
    public u8 SpriteEffects;
}

/// <summary> Superbatcher API. Steals all draw calls that occur in its scope. </summary>
public static class SuperBatching {
    /// <summary> Superbatcher capturing scope handle. </summary>
    public readonly ref struct Handle {
        public readonly u16 Index;

        internal Handle(u16 index) {
            Index = index;
        }

        /// <summary> Returns a slice containing the recorded sprites. </summary>
        public readonly ReadOnlySpan<SpriteEntry> GetSprites()
            => Impl.GetEntries(Index);

        /// <summary> Ends the capturing scope. </summary>
        public readonly void Dispose() {
            Impl.PopBatch(Index);
        }
    }

    /// <summary> Begins a superbatcher capture, returning a scope that must later be disposed. </summary>
    public static Handle Record() {
        return new Handle(Impl.PushBatch());
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class SuperBatchingImpl : ModSystem {
    private struct BatchData() {
        public u32 EntryCount;
        public SpriteEntry[] Entries = new SpriteEntry[32];
    }

    /// <summary> The batch stack's buffer. </summary>
    private static BatchData[] stack = [];
    /// <summary> The current stack level. </summary>
    [ThreadStatic]
    private static u16 stackSize;

    public override void Load() {
        ModLogging.Info($"Initializing {nameof(SuperBatching)}...");

        MonoModHooks.Modify(
            typeof(SpriteBatch).GetMethod("PushSprite", BindingFlags.Instance | BindingFlags.NonPublic)!,
            PushSpriteInjection
        );
        MonoModHooks.Modify(
            typeof(SpriteBatch).GetMethod("End", BindingFlags.Instance | BindingFlags.Public)!,
            EndInjection
        );
    }

    public static Span<SpriteEntry> GetEntries(u16 index) {
        ref readonly var batch = ref stack[index];
        return batch.Entries.AsSpan(0, (i32)batch.EntryCount);
    }
    /// <summary> Creates a new batch, pushing it on the stack. </summary>
    public static u16 PushBatch() {
        u16 idx = stackSize;
        stackSize += 1;

        if (stack.Length < stackSize) {
            i32 oldSize = stack.Length;
            Array.Resize(ref stack, (i32)BitOperations.RoundUpToPowerOf2((u32)idx + 1));
            for (i32 i = oldSize; i < stack.Length; i++) stack[i] = new();
        }

        stack[idx].EntryCount = 0;
        return idx;
    }
    /// <summary> Finishes a batch, popping it from the stack. </summary>
    public static void PopBatch(u16 index) {
        Debug.Assert(index == stackSize - 1);
        checked {
            stackSize -= 1;
        }
    }

    private static void EndInjection(ILContext ctx) {
        var il = new ILCursor(ctx);

        // var skipReturnLabel = il.DefineLabel();
        // il.EmitDelegate(InActiveBatch);
        // il.EmitBrfalse(skipReturnLabel);
        // il.EmitRet();
        // il.MarkLabel(skipReturnLabel);
    }
    private static void PushSpriteInjection(ILContext ctx) {
        var il = new ILCursor(ctx);

#if RELEASE && false
        //TODO: Insert the body of CaptureSprite here directly.
        il.Instrs.Clear();
        throw new NotImplementedException();
#else
        var skipReturnLabel = il.DefineLabel();

        for (i32 i = 0; i < 17; i++) il.EmitLdarg(i);
        il.EmitDelegate(CaptureSprite);
        
        il.EmitBrfalse(skipReturnLabel);
        il.EmitRet();
        il.MarkLabel(skipReturnLabel);
#endif

        //MonoModHooks.DumpIL(GraphicsMod.Instance, ctx);
    }

    private static bool InActiveBatch() {
        return stackSize != 0;
    }

    private static bool CaptureSprite(SpriteBatch sb, Texture2D texture, f32 sourceX, f32 sourceY, f32 sourceW, f32 sourceH, f32 destinationX, f32 destinationY, f32 destinationW, f32 destinationH, Color color, f32 originX, f32 originY, f32 rotationSin, f32 rotationCos, f32 depth, u8 spriteEffects) {
        if (!InActiveBatch()) {
            return false;
        }

        int stackIndex = stackSize - 1;
        ref var data = ref stack[stackIndex];
        u32 id = data.EntryCount;
        data.EntryCount += 1;

        if (id >= data.Entries.Length) {
            Array.Resize(ref data.Entries, (i32)BitOperations.RoundUpToPowerOf2(id + 1));
        }

        SpriteEntry entry;

        Effect effect = sb.GetCustomEffect() ?? sb.GetDefaultEffect();
        Debug.Assert(effect != null);
        
        entry.Shader = effect;
        // entry.ShaderHandle = effect.GetHandle();
        // entry.ShaderChangesHandle = effect.GetStateChangesHandle();
        entry.TextureHandle = texture.GetHandle();
        entry.Color = color;
        entry.Source = new Vector4(sourceX, sourceY, sourceW, sourceH);
        entry.Destination = new Vector4(destinationX, destinationY, destinationW, destinationH);
        entry.Origin = new Vector2(originX, originY);
        entry.RotationSin = rotationSin;
        entry.RotationCos = rotationCos;
        entry.Depth = depth;
        entry.SpriteEffects = spriteEffects;

        data.Entries[id] = entry;

        return true;
    }
}
