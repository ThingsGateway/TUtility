/*
 * 版权属于：yitter(yitter@126.com)
 * 开源地址：https://github.com/yitter/idgenerator
 * 版权协议：MIT
 * 版权说明：只要保留本版权，你可以免费使用、修改、分发本代码。
 * 免责条款：任何因为本代码产生的系统、法律、政治、宗教问题，均与版权所有者无关。
 * 
 */

namespace TUtility
{
    /// <summary>
    /// 这是一个调用的例子，默认情况下，单机集成者可以直接使用 NextId()。
    /// </summary>
    public static class YitIdHelper
    {
        /// <summary>串行化显式配置和默认初始化，避免首次并发取号时发布多个序列状态。</summary>
        private static readonly object InitializationLock = new();

        /// <summary>全进程共享的生成器，通过易失读写发布完整初始化后的状态。</summary>
        private static DefaultIdGenerator? _IdGenInstance;

        /// <summary>
        /// 获取 ID 生成器实例。
        /// </summary>
        public static DefaultIdGenerator IdGenInstance => Volatile.Read(ref _IdGenInstance)!;

        /// <summary>
        /// 在应用启动阶段设置生成器参数，与默认初始化共用发布锁。
        /// </summary>
        /// <param name="options">当前进程的取号配置。</param>
        public static void SetIdGenerator(IdGeneratorOptions options)
        {
            lock (InitializationLock)
            {
                Volatile.Write(ref _IdGenInstance, new DefaultIdGenerator(options));
            }
        }

        /// <summary>
        /// 从同一生成器取得唯一标识，未显式配置时仅初始化一次默认实例。
        /// </summary>
        /// <returns>当前生成器产生的标识。</returns>
        public static long NextId()
        {
            var generator = Volatile.Read(ref _IdGenInstance);
            if (generator is null)
            {
                lock (InitializationLock)
                {
                    generator = _IdGenInstance;
                    if (generator is null)
                    {
                        generator = new DefaultIdGenerator(new IdGeneratorOptions(1));
                        Volatile.Write(ref _IdGenInstance, generator);
                    }
                }
            }

            return generator.NewLong();
        }

    }
}
