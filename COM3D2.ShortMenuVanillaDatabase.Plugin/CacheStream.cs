using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ShortMenuVanillaDatabase
{
	// The first occurrence of a symbol defines its name. Later occurrences refer to
	// that file-local slot. Game enum values can move between builds.
	internal sealed class EnumNames<T> where T : struct, Enum
	{
		private readonly Dictionary<T, ushort> _slots = new Dictionary<T, ushort>();
		private readonly List<T> _values = new List<T>();

		internal void Write(BinaryWriter writer, T value)
		{
			if (_slots.TryGetValue(value, out var slot))
			{
				writer.Write(slot);
				return;
			}
			var name = Enum.GetName(typeof(T), value);
			if (name == null) throw new InvalidDataException("Unnamed " + typeof(T).Name);
			slot = checked((ushort)_slots.Count);
			_slots.Add(value, slot);
			writer.Write(slot);
			writer.Write(name);
		}

		internal T Read(BinaryReader reader)
		{
			var slot = reader.ReadUInt16();
			if (slot < _values.Count) return _values[slot];
			if (slot != _values.Count) throw new InvalidDataException("Invalid enum reference");
			var name = reader.ReadString();
			// Enum.Parse alone also accepts decimal strings.
			if (!Enum.IsDefined(typeof(T), name)) throw new InvalidDataException("Unknown " + typeof(T).Name + ": " + name);
			var value = (T)Enum.Parse(typeof(T), name);
			_values.Add(value);
			return value;
		}
	}

	internal sealed class CacheReader : BinaryReader
	{
		private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
		private readonly long _length;
		private byte[] _buffer = new byte[1024];

		internal CacheReader(Stream stream) : base(stream, Utf8)
		{
			// The bounded wrapper keeps payload length and position independent of read-ahead.
			_length = stream.Length;
		}

		// Match BinaryWriter's UTF-8 length prefix without allocating a byte array
		// per field on old Mono. Check a large length before growing the buffer.
		public override string ReadString()
		{
			var length = Read7BitEncodedInt();
			if (length < 0) throw new InvalidDataException("Invalid string length");
			if (length == 0) return string.Empty;
			if (length > _buffer.Length)
			{
				if (length > _length - BaseStream.Position) throw new EndOfStreamException();
				_buffer = new byte[length];
			}
			var offset = 0;
			while (offset < length)
			{
				var read = BaseStream.Read(_buffer, offset, length - offset);
				if (read == 0) throw new EndOfStreamException();
				offset += read;
			}
			return Utf8.GetString(_buffer, 0, length);
		}

		internal string ReadOptional() => ReadBoolean() ? ReadString() : null;

		internal int ReadCount(int minimumRecordSize)
		{
			var count = ReadInt32();
			if (count < 0 || count > (_length - BaseStream.Position) / minimumRecordSize)
				throw new InvalidDataException("Invalid record count");
			return count;
		}
	}

	// Buffer above the file so the checksum runs once per block, even for byte
	// fields. Only the format tag and checksum itself are outside the payload.
	internal sealed class CacheStream : FileStream
	{
		private const int BufferSize = 65536;
		private const string Format = "SVD4";
		private uint _checksum = 2166136261;

		private CacheStream(string path, FileMode mode, FileAccess access)
			: base(path, mode, access, FileShare.Read, 4096, FileOptions.SequentialScan) { }

		internal static T ReadCache<T>(string path, Func<CacheReader, T> decode)
		{
			using (var file = new CacheStream(path, FileMode.Open, FileAccess.Read))
			{
				var length = file.Length;
				var header = new byte[8];
				if (length < header.Length || file.ReadHeader(header) != header.Length || Encoding.ASCII.GetString(header, 0, 4) != Format)
					throw new InvalidDataException("Invalid cache format");
				using (var reader = new CacheReader(new BoundedCacheReadStream(new BufferedStream(file, BufferSize), length - header.Length)))
				{
					var result = decode(reader);
					if (reader.BaseStream.ReadByte() != -1)
						throw new InvalidDataException("Trailing cache payload");
					if (file._checksum != BitConverter.ToUInt32(header, 4))
						throw new InvalidDataException("Cache checksum mismatch");
					return result;
				}
			}
		}

		internal static void WriteCache(string path, Action<BinaryWriter> encode)
		{
			using (var file = new CacheStream(path, FileMode.CreateNew, FileAccess.Write))
			using (var writer = new BinaryWriter(new BufferedStream(file, BufferSize), new UTF8Encoding(false, true)))
			{
				file.Position = 8;
				encode(writer);
				writer.Flush();
				file.WriteHeader();
			}
		}

		private int ReadHeader(byte[] header) => base.Read(header, 0, header.Length);

		private void WriteHeader()
		{
			Position = 0;
			base.Write(Encoding.ASCII.GetBytes(Format), 0, 4);
			base.Write(BitConverter.GetBytes(_checksum), 0, 4);
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			var read = base.Read(buffer, offset, count);
			UpdateChecksum(buffer, offset, read);
			return read;
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			UpdateChecksum(buffer, offset, count);
			base.Write(buffer, offset, count);
		}

		private void UpdateChecksum(byte[] buffer, int offset, int count)
		{
			var hash = _checksum;
			for (var i = offset; i < offset + count; i++)
				hash = unchecked((hash ^ buffer[i]) * 16777619);
			_checksum = hash;
		}

		internal static void WriteOptional(BinaryWriter writer, string value)
		{
			writer.Write(value != null);
			if (value != null) writer.Write(value);
		}
	}

	internal sealed class BoundedCacheReadStream : Stream
	{
		private readonly Stream _stream;
		private readonly long _length;
		private long _remaining;

		internal BoundedCacheReadStream(Stream stream, long length)
		{
			_stream = stream;
			_length = length;
			_remaining = length;
		}

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => _length;
		public override long Position { get => _length - _remaining; set => throw new NotSupportedException(); }
		public override void Flush() => throw new NotSupportedException();
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

		public override int Read(byte[] buffer, int offset, int count)
		{
			if (_remaining == 0) return 0;
			var read = _stream.Read(buffer, offset, (int)Math.Min(count, _remaining));
			_remaining -= read;
			return read;
		}

		public override int ReadByte()
		{
			if (_remaining == 0) return -1;
			var value = _stream.ReadByte();
			if (value >= 0) _remaining--;
			return value;
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) _stream.Dispose();
			base.Dispose(disposing);
		}
	}
}
