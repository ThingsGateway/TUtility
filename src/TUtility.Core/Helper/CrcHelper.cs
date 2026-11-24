

namespace TUtility;

/// <summary>
/// CRC16验证
/// </summary>
public static class CrcHelper
{
    /// <summary>
    /// 通过指定多项式码来获取对应的数据的CRC校验码
    /// </summary>
    /// <param name="bytes">需要校验的数据，不包含CRC字节</param>
    /// <returns>返回带CRC校验码的字节数组，可用于串口发送</returns>
    public static byte[] Crc16Only(ReadOnlySpan<byte> bytes)
    {
        return Crc16Only(bytes, 0xA001);
    }

    /// <summary>
    /// 通过指定多项式码来获取对应的数据的CRC校验码
    /// </summary>
    /// <param name="bytes">需要校验的数据，不包含CRC字节</param>
    /// <param name="xdapoly">多项式</param>
    /// <returns>返回带CRC校验码的字节数组，可用于串口发送</returns>
    public static byte[] Crc16Only(ReadOnlySpan<byte> bytes, int xdapoly)
    {
        int length = bytes.Length;
        int num = 0xFFFF;

        for (int i = 0; i < length; i++)
        {
            num = num ^ bytes[i];

            for (int j = 0; j < 8; j++)
            {
                int num2 = num & 1;
                num >>= 1;
                if (num2 == 1)
                {
                    num ^= xdapoly;
                }
            }
        }


        return new byte[]
        {
            (byte)(num & 0xFFu),
            (byte)(num >> 8)
        };

    }



    /// <summary>
    /// 通过指定多项式码来获取对应的数据的CRC校验码
    /// </summary>
    /// <param name="sequence">需要校验的数据，不包含CRC字节</param>
    /// <returns>返回带CRC校验码的字节数组，可用于串口发送</returns>
    public static byte[] Crc16Only(ReadOnlySequence<byte> sequence)
    {
        return Crc16Only(sequence, 0xA001);
    }

    /// <summary>
    /// 通过指定多项式码来获取对应的数据的CRC校验码
    /// </summary>
    /// <param name="sequence">需要校验的数据，不包含CRC字节</param>
    /// <param name="xdapoly">多项式</param>
    /// <returns>返回带CRC校验码的字节数组，可用于串口发送</returns>
    public static byte[] Crc16Only(ReadOnlySequence<byte> sequence, int xdapoly)
    {
        int num = 0xFFFF;

        foreach (var segment in sequence)
        {
            var span = segment.Span;
            for (int i = 0; i < span.Length; i++)
            {
                num = num ^ span[i];

                for (int j = 0; j < 8; j++)
                {
                    int num2 = num & 1;
                    num >>= 1;
                    if (num2 == 1)
                    {
                        num ^= xdapoly;
                    }
                }
            }
        }

        return new byte[]
        {
                (byte)(num & 0xFFu),
                (byte)(num >> 8)
        };

    }

}
