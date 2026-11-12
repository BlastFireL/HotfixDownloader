using System.Collections.Generic;
using System.IO;

namespace StarRailHotfix;

internal static class Proto
{
	internal record Field(int Number, int Wire, ulong Value, byte[]? Bytes);

	internal static List<Field> Read(byte[] data)
	{
		int pos = 0;
		List<Field> list = new List<Field>();
		while (pos < data.Length)
		{
			ulong num = Varint();
			int num2 = (int)(num >> 3);
			int num3 = (int)(num & 7);
			if (num2 <= 0 || num >> 3 > 536870911)
			{
				throw new InvalidDataException("protobuf 字段号无效。");
			}
			ulong num4;
			switch (num3)
			{
			case 0:
				list.Add(new Field(num2, num3, Varint(), null));
				continue;
			case 1:
				num4 = 8uL;
				break;
			case 2:
				num4 = Varint();
				break;
			case 5:
				num4 = 4uL;
				break;
			default:
				throw new InvalidDataException("protobuf Wire Type 不支持。");
			}
			ulong num5 = num4;
			if (num5 > (ulong)(data.Length - pos))
			{
				throw new InvalidDataException("protobuf 字段被截断。");
			}
			byte[]? bytes = ((num3 == 2) ? data[pos..(pos + (int)num5)] : null);
			pos += (int)num5;
			list.Add(new Field(num2, num3, 0uL, bytes));
		}
		return list;
		ulong Varint()
		{
			ulong num6 = 0uL;
			for (int i = 0; i < 10; i++)
			{
				if (pos >= data.Length)
				{
					throw new InvalidDataException("protobuf Varint 被截断。");
				}
				byte b = data[pos++];
				if (i == 9 && b > 1)
				{
					throw new InvalidDataException("protobuf Varint 溢出。");
				}
				num6 |= (ulong)((long)(b & 0x7F) << 7 * i);
				if ((b & 0x80) == 0)
				{
					return num6;
				}
			}
			throw new InvalidDataException("protobuf Varint 无效。");
		}
	}
}
