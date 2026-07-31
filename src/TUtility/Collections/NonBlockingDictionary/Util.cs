using System.Diagnostics;

namespace System.Collections.Concurrent
{
    internal static class Util
    {
        // returns 2^x >= size
        internal static int AlignToPowerOfTwo(int size)
        {
            Debug.Assert(size > 0);

            size--;
            size |= size >> 1;
            size |= size >> 2;
            size |= size >> 4;
            size |= size >> 8;
            size |= size >> 16;
            return size + 1;
        }

        /// <summary>
        /// 返回不小于请求值的最小素数，降低周期性哈希与容量产生整除聚集的概率。
        /// </summary>
        internal static int GetPrime(int minimum)
        {
            Debug.Assert(minimum > 0);

            int candidate = minimum | 1;
            while (candidate > 0)
            {
                if (IsPrime(candidate))
                {
                    return candidate;
                }

                candidate += 2;
            }

            throw new OverflowException("哈希表容量已超过支持的范围。");
        }

        /// <summary>
        /// 使用试除法判断扩容候选值是否为素数，该路径仅在创建新表时执行。
        /// </summary>
        private static bool IsPrime(int candidate)
        {
            if ((candidate & 1) == 0)
            {
                return candidate == 2;
            }

            for (int divisor = 3; divisor <= candidate / divisor; divisor += 2)
            {
                if (candidate % divisor == 0)
                {
                    return false;
                }
            }

            return candidate != 1;
        }
    }
}
