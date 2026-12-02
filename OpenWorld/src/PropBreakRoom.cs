using System;
using System.Buffers.Binary;

namespace HalfGripOpenWorld
{
	/// <summary>A live break addressed by world tile and prop index, with the debris velocity in world axes.</summary>
	internal static class PropBreakRoom
	{
		internal const byte Tag = 0xC3;
		internal const float MaxVelocity = 40f;
		private const byte Version = 1;
		private const int Size = 30;

		internal static byte[] Write(int seed, long tile, int index, float vx, float vy, float vz)
		{
			byte[] data = new byte[Size];
			data[0] = Tag;
			data[1] = Version;
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2, 4), seed);
			BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(6, 8), tile);
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14, 4), index);
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(18, 4), BitConverter.SingleToInt32Bits(vx));
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(22, 4), BitConverter.SingleToInt32Bits(vy));
			BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(26, 4), BitConverter.SingleToInt32Bits(vz));
			return data;
		}

		internal static bool TryRead(byte[] data, int seed, out long tile, out int index, out float vx, out float vy, out float vz)
		{
			tile = 0;
			index = -1;
			vx = vy = vz = 0f;
			if (data == null || data.Length != Size || data[0] != Tag || data[1] != Version ||
				BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(2, 4)) != seed) return false;
			tile = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(6, 8));
			index = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(14, 4));
			vx = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(18, 4)));
			vy = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(22, 4)));
			vz = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(26, 4)));
			// Allow for rounding when the sender clamps the velocity vector.
			float limit = MaxVelocity + 0.01f;
			return index >= 0 && vx * vx + vy * vy + vz * vz <= limit * limit;
		}
	}
}
