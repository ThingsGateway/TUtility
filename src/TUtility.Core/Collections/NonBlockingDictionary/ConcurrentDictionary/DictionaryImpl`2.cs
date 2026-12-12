// Copyright (c) Vladimir Sadov. All rights reserved.
//
// This file is distributed under the MIT License. See LICENSE.md for details.

#nullable disable

using System.Runtime.CompilerServices;

namespace System.Collections.Concurrent
{
    internal abstract class DictionaryImpl<TKey, TValue>
        : DictionaryImpl
    {
        /// <summary>每种值类型只计算一次空值能力，供存储转换和写入校验复用。</summary>
        internal static readonly bool ValueCanBeNull = default(TValue) is null;

        /// <summary>区分引用值与可空结构值的还原方式，避免每张内部表重复保存类型信息。</summary>
        private static readonly bool _valueIsValueType = typeof(TValue).IsValueType;

        internal IEqualityComparer<TKey> _keyComparer;

        internal abstract void Clear();
        internal abstract int Count { get; }

        /// <summary>返回当前哈希表逻辑容量。</summary>
        internal abstract int Capacity { get; }

        /// <summary>返回当前哈希表各槽位段长度。</summary>
        internal abstract int[] SegmentLengths { get; }

        internal abstract object TryGetValue(TKey key);
        internal abstract bool PutIfMatch(TKey key, TValue newVal, ref TValue oldValue, ValueMatch match);
        internal abstract bool RemoveIfMatch(TKey key, ref TValue oldValue, ValueMatch match);
        internal abstract TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory);

        internal abstract Snapshot GetSnapshot();

        internal abstract class Snapshot
        {
            protected int _idx;
            protected TKey _curKey;
            protected TValue _curValue;

            public abstract int Count { get; }
            public abstract bool MoveNext();
            public abstract void Reset();

            internal DictionaryEntry Entry
            {
                get
                {
                    return new DictionaryEntry(_curKey, _curValue);
                }
            }

            internal KeyValuePair<TKey, TValue> Current
            {
                get
                {
                    return new KeyValuePair<TKey, TValue>(this._curKey, _curValue);
                }
            }
        }

        /// <summary>将非可空结构值存入可更新包装，引用及可空值沿用原始对象和空值哨兵。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static object ToObjectValue(TValue value)
        {
            if (!ValueCanBeNull)
            {
                return new Boxed<TValue>(value);
            }

            return (object)value ?? NULLVALUE;
        }

        /// <summary>统一还原公开读取与内部快照的值，保留可空值和空值哨兵的表示。</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static TValue FromObjectValue(object obj)
        {
            // regular value type
            if (!ValueCanBeNull)
            {
                return Unsafe.As<Boxed<TValue>>(obj).Value;
            }

            // null
            if (obj == NULLVALUE)
            {
                return default(TValue);
            }

            // ref type
            if (!_valueIsValueType)
            {
                return Unsafe.As<object, TValue>(ref obj);
            }

            // nullable
            return (TValue)obj;
        }
    }
}
