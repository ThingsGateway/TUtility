// Copyright (c) Vladimir Sadov. All rights reserved.
//
// This file is distributed under the MIT License. See LICENSE.md for details.

#nullable disable

using System.Runtime.CompilerServices;

namespace System.Collections.Concurrent
{
    internal abstract class DictionaryImpl
    {
        internal enum ValueMatch
        {
            Any,            // sets new value unconditionally, used by index set and TryRemove(key)
            NullOrDead,     // set value if original value is null or dead, used by Add/TryAdd
            NotNullOrDead,  // set value if original value is alive, used by Remove
            OldValue,       // sets new value if old value matches
        }

        internal sealed class Prime
        {
            internal object originalValue;

            public Prime(object originalValue)
            {
                this.originalValue = originalValue;
            }
        }

        internal static readonly object TOMBSTONE = new object();
        internal static readonly Prime TOMBPRIME = new Prime(TOMBSTONE);
        internal static readonly object NULLVALUE = new object();

        // represents a trivially copied empty entry
        // we insert it in the old table during rehashing
        // to reduce chances that more entries are added
        protected const int TOMBPRIMEHASH = 1 << 31;

        // we cannot distigush zero keys from uninitialized state
        // so we force them to have this special hash instead
        protected const int ZEROHASH = 1 << 30;

        // all regular hashes have both these bits set
        // to be different from either 0, TOMBPRIMEHASH or ZEROHASH
        // having only these bits set in a case of Ref key means that the slot is permanently deleted.
        protected const int SPECIAL_HASH_BITS = TOMBPRIMEHASH | ZEROHASH;

        protected const int REPROBE_LIMIT = 4;
        protected const int REPROBE_LIMIT_SHIFT = 8;

        /// <summary>
        /// 根据逻辑容量计算允许的最大探测次数，所有读写路径必须使用同一上限。
        /// </summary>
        protected static int ReprobeLimit(int capacity)
        {
            return REPROBE_LIMIT + (capacity >> REPROBE_LIMIT_SHIFT);
        }

        protected static bool EntryValueNullOrDead(object entryValue)
        {
            return entryValue == null || entryValue == TOMBSTONE;
        }

        /// <summary>
        /// 将完整哈希均匀映射到任意逻辑容量的首个槽位。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static int ReduceHashToIndex(int fullHash, int capacity, ulong fastModMultiplier)
        {
            var h = (uint)fullHash;
            h ^= h >> 15;
            h ^= h >> 8;
            h += (h >> 3) * 2654435769u;

            return (int)FastMod(h, (uint)capacity, fastModMultiplier);
        }

        /// <summary>
        /// 线性移动到下一槽位，并在达到逻辑容量时回绕。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected static int NextProbeIndex(int index, int capacity)
        {
            index++;
            return index == capacity ? 0 : index;
        }

        /// <summary>
        /// 为固定除数预计算快速取模乘数，使热路径无需执行整数除法。
        /// </summary>
        protected static ulong GetFastModMultiplier(uint divisor) => ulong.MaxValue / divisor + 1;

        /// <summary>
        /// 使用预计算乘数完成无除法取模，结果与无符号整数余数运算一致。
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint FastMod(uint value, uint divisor, ulong multiplier)
        {
            return (uint)((((multiplier * value) >> 32) + 1) * divisor >> 32);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static object ToObjectValue<TValue>(TValue value)
        {
            if (default(TValue) != null)
            {
                return new Boxed<TValue>(value);
            }

            return (object)value ?? NULLVALUE;
        }
    }
}
