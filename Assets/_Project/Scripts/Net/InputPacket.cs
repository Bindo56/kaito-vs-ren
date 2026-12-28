using System;
using System.Buffers.Binary;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.Net
{
    public enum MessageType : byte
    {
        Input = 1,
        Hash = 2,
        /// <summary>"I have the ticket of this match": see <see cref="MatchGreeting"/>.</summary>
        Hello = 3,
    }

    /// <summary>
    /// The per-tick packet (NETWORKING.md section 5.3): the sender's unacknowledged inputs, its ack of
    /// ours, its frame and frame advantage for time sync, and a tick stamp echoed back to measure the
    /// round trip. Little-endian, at most <see cref="MaxSize"/> bytes.
    /// </summary>
    public struct InputPacket
    {
        public const int MaxInputs = 16;
        const int HeaderSize = 1 + 4 + 4 + 1 + 4 + 1 + 2 + 2;
        public const int MaxSize = HeaderSize + MaxInputs * 2;

        /// <summary>The sender's current frame.</summary>
        public int SenderFrame;
        /// <summary>Frame of <see cref="Inputs"/>[0].</summary>
        public int FirstFrame;
        public int Count;
        /// <summary>Newest of our frames the sender holds with no gap, or -1.</summary>
        public int Ack;
        /// <summary>Sender's frame minus its estimate of ours.</summary>
        public sbyte Advantage;
        /// <summary>Sender's tick counter when sent.</summary>
        public ushort Stamp;
        /// <summary>The newest <see cref="Stamp"/> the sender received from us.</summary>
        public ushort Echo;
        public InputFrame[] Inputs;

        public int Write(Span<byte> buffer)
        {
            if (Count < 0 || Count > MaxInputs) throw new ArgumentOutOfRangeException(nameof(Count));
            buffer[0] = (byte)MessageType.Input;
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(1), SenderFrame);
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(5), FirstFrame);
            buffer[9] = (byte)Count;
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(10), Ack);
            buffer[14] = (byte)Advantage;
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(15), Stamp);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(17), Echo);
            for (int i = 0; i < Count; i++)
                BinaryPrimitives.WriteUInt16LittleEndian(buffer.Slice(HeaderSize + i * 2), Inputs[i].Bits);
            return HeaderSize + Count * 2;
        }

        /// <summary>Reads into this packet, reusing <see cref="Inputs"/>. False if the bytes are not a valid packet.</summary>
        public bool Read(ReadOnlySpan<byte> data)
        {
            if (data.Length < HeaderSize || data[0] != (byte)MessageType.Input) return false;
            int count = data[9];
            if (count > MaxInputs || data.Length < HeaderSize + count * 2) return false;
            SenderFrame = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(1));
            FirstFrame = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(5));
            Count = count;
            Ack = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(10));
            Advantage = (sbyte)data[14];
            Stamp = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(15));
            Echo = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(17));
            if (Inputs == null || Inputs.Length < MaxInputs) Inputs = new InputFrame[MaxInputs];
            for (int i = 0; i < count; i++)
                Inputs[i] = new InputFrame(BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(HeaderSize + i * 2)));
            return true;
        }
    }

    /// <summary>A confirmed frame's state hash, for desync detection. 9 bytes.</summary>
    public struct HashPacket
    {
        public const int Size = 9;
        public int Frame;
        public uint Hash;

        public int Write(Span<byte> buffer)
        {
            buffer[0] = (byte)MessageType.Hash;
            BinaryPrimitives.WriteInt32LittleEndian(buffer.Slice(1), Frame);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.Slice(5), Hash);
            return Size;
        }

        public bool Read(ReadOnlySpan<byte> data)
        {
            if (data.Length < Size || data[0] != (byte)MessageType.Hash) return false;
            Frame = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(1));
            Hash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(5));
            return true;
        }
    }
}
