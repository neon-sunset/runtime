// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;

public class StaticReadonlyStructNullness
{
    private static readonly Layout s_data = CreateLayout();
    private static Layout s_mutable;
    private static int s_sideEffect;

    [Fact]
    public static void TestEntryPoint()
    {
        RuntimeHelpers.RunClassConstructor(typeof(StaticReadonlyStructNullness).TypeHandle);
        TestReferences();

        s_data.First!.Value = 42;
        s_data.Nested.Value!.Value = 43;
        s_data.Array![0] = 44;
        Assert.Equal(129, ReadContents());

        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        Assert.Equal(129, ReadContents());
        TestReferences();
        Increment();
        Assert.Equal(130, ReadContents());

        s_sideEffect = 0;
        Assert.Throws<NullReferenceException>(() => ReadNull());
        Assert.Equal(1, s_sideEffect);

        s_mutable = default;
        Assert.False(HasMutableReference());
        s_mutable = CreateLayout();
        Assert.True(HasMutableReference());
        s_mutable = default;
        Assert.False(HasMutableReference());

        Assert.True(ThreadStatics.HasReference());
        bool otherThreadHasReference = true;
        Thread thread = new(() => otherThreadHasReference = ThreadStatics.HasReference());
        thread.Start();
        thread.Join();
        Assert.False(otherThreadHasReference);
        Assert.True(ThreadStatics.HasReference());

        Assert.True(Initializing.HasReference());
        Assert.True(Generic<int>.HasReference());
        Assert.False(Generic<string>.HasReference());
        Assert.True(Generic<object>.HasReference());
    }

    public static void TestReferences()
    {
        Assert.True(HasFirstReference());
        Assert.True(HasSecondReference());
        Assert.True(HasNestedReference());
        Assert.False(HasNullReference());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Layout CreateLayout() => new()
    {
        First = new Cell(),
        Second = new Cell(),
        Nested = new Nested { Value = new Cell() },
        Array = new int[1],
        Null = null
    };

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HasFirstReference()
    {
        // ARM64: mov w0, #1
        // ARM64: ret
        // X64: mov eax, 1
        // X64: ret
        return s_data.First is not null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HasSecondReference()
    {
        // ARM64: mov w0, #1
        // ARM64: ret
        // X64: mov eax, 1
        // X64: ret
        return s_data.Second is not null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HasNestedReference()
    {
        // ARM64: mov w0, #1
        // ARM64: ret
        // X64: mov eax, 1
        // X64: ret
        return s_data.Nested.Value is not null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HasNullReference() => s_data.Null is not null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReadContents() => s_data.First!.Value + s_data.Nested.Value!.Value + s_data.Array![0];

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Increment()
    {
        // ARM64-NOT: ldrsb
        // ARM64: ret
        Interlocked.Increment(ref MemoryMarshal.GetArrayDataReference(s_data.Array!));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReadNull()
    {
        s_sideEffect++;
        return s_data.Null!.Value;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool HasMutableReference() => s_mutable.First is not null;

    private sealed class Cell
    {
        public int Value;
    }

    private struct Nested
    {
        public Cell? Value;
    }

    private struct Layout
    {
        public Cell? First;
        public Cell? Second;
        public Nested Nested;
        public int[]? Array;
        public Cell? Null;
    }

    private static class ThreadStatics
    {
        [ThreadStatic]
        private static readonly Layout s_data = CreateLayout();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool HasReference() => s_data.First is not null;
    }

    private static class Initializing
    {
        private static readonly Layout s_data;

        static Initializing()
        {
            Assert.False(HasReference());
            s_data = CreateLayout();
            Assert.True(HasReference());
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool HasReference() => s_data.First is not null;
    }

    private static class Generic<T>
    {
        private static readonly Layout s_data = typeof(T) == typeof(string) ? default : CreateLayout();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool HasReference() => s_data.Nested.Value is not null;
    }
}
