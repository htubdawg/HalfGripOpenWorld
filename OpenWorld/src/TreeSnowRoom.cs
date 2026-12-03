using System;
using System.Buffers.Binary;

namespace HalfGripOpenWorld
{
	/// <summary>One live strike, addressed by world tile and deterministic tree index within it.</summary>
	internal static class TreeSnowRoom
	{
		internal const byte Tag = 0xC2;
		private const byte Version = 2; // Earlier builds used season-dependent tree indices.
		private const int Size = 18;

		internal static byte[] Write(int seed, long tile, int tree)
		{
			byte[] data = new byte[Size];
			data[0] = Tag;
			data[1] = Version;
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2, 4), seed);
			BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(6, 8), tile);
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14, 4), tree);
			return data;
		}

		internal static bool TryRead(byte[] data, int seed, out long tile, out int tree)
		{
			tile = 0;
			tree = -1;
			if (data == null || data.Length != Size || data[0] != Tag || data[1] != Version ||
				BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(2, 4)) != seed) return false;
			tile = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(6, 8));
			tree = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(14, 4));
			return tree >= 0;
		}
	}
}
