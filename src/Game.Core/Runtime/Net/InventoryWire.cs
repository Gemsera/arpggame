using System;
using System.Collections.Generic;
using System.Text;
using Game.Core.Characters;
using Game.Core.Items;

namespace Game.Core.Net
{
    /// <summary>
    /// Encodes <see cref="InventoryMessage"/>s to bytes and back, so one RPC type can carry every kind as a byte payload.
    /// Pure C#: the Unity serializer only copies the payload, and every rule about sizes lives (and is tested) here.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Layout: kind (1 byte) first, then the kind's fields. Integers are little-endian; floats and doubles are their IEEE
    /// bits; strings are a 1-byte UTF-8 length then the bytes; booleans are one byte (0 or 1).
    /// </para>
    /// <list type="bullet">
    /// <item>Reset: nothing.</item>
    /// <item>ItemData: handle (u32), then the snapshot: format (u8), base id, item level (i32), mod cap (u8), identified
    /// (bool), rarity (u8), mod count (u8), each mod (id, tier index u8, value count u8, each value low f32 + high f32),
    /// child count (u8, always 0 for now).</item>
    /// <item>ItemPlaced: handle (u32), location kind (u8), then grid x (i16) + y (i16) or container id + slot id, then
    /// inactive (bool).</item>
    /// <item>ItemGone: handle (u32).</item>
    /// <item>MoveResult: sequence (u16), handle (u32), outcome (u8), unmet count (u8), each unmet (kind u8, required
    /// i32, actual f64).</item>
    /// </list>
    /// <para>
    /// Limits keep every message within <see cref="MaxPayload"/>: at most <see cref="MaxMods"/> mods,
    /// <see cref="MaxValuesPerMod"/> values per mod, <see cref="MaxIdBytes"/> bytes per id and <see cref="MaxUnmet"/>
    /// unmet requirements. The largest item allowed by the limits is about 960 bytes. Encoding refuses (with a reason)
    /// anything outside them; decoding refuses anything malformed. Neither throws for bad content.
    /// </para>
    /// <para>
    /// Enum bytes (move outcome, rarity, requirement kind, location kind) are checked with Enum.IsDefined, never against
    /// a hard-coded last value, so a member added at the end of one of those enums is accepted without touching this
    /// file. A test round-trips every member of each.
    /// </para>
    /// </remarks>
    public static class InventoryWire
    {
        /// <summary>The most bytes one message may take: one RPC, well within one packet.</summary>
        public const int MaxPayload = 1000;

        public const int MaxMods = 12;
        public const int MaxValuesPerMod = 3;
        public const int MaxIdBytes = 48;
        public const int MaxUnmet = 4;

        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        // --- encoding ---

        /// <summary>
        /// Writes the message into <paramref name="buffer"/> (at least <see cref="MaxPayload"/> bytes). False, with the
        /// reason, when the message breaks a limit; the buffer's content is then undefined.
        /// </summary>
        public static bool TryEncode(InventoryMessage message, byte[] buffer, out int length, out string error)
        {
            if (message == null)
                throw new ArgumentNullException(nameof(message));
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            if (buffer.Length < MaxPayload)
                throw new ArgumentException($"The buffer must hold at least {MaxPayload} bytes.", nameof(buffer));

            var w = new Writer(buffer);
            error = Write(ref w, message);
            if (error == null && w.Overflowed)
                error = $"The message needs more than {MaxPayload} bytes.";
            length = error == null ? w.Position : 0;
            return error == null;
        }

        private static string Write(ref Writer w, InventoryMessage m)
        {
            w.U8((byte)m.Kind);
            switch (m.Kind)
            {
                case InventoryMessageKind.Reset:
                    return null;

                case InventoryMessageKind.ItemData:
                    w.U32(m.Handle);
                    return WriteSnapshot(ref w, m.Snapshot);

                case InventoryMessageKind.ItemPlaced:
                    w.U32(m.Handle);
                    w.U8((byte)m.LocationKind);
                    if (m.LocationKind == ItemLocationKind.Grid)
                    {
                        if (m.X < short.MinValue || m.X > short.MaxValue || m.Y < short.MinValue || m.Y > short.MaxValue)
                            return $"Cell ({m.X}, {m.Y}) doesn't fit 16 bits.";
                        w.I16((short)m.X);
                        w.I16((short)m.Y);
                    }
                    else if (m.LocationKind == ItemLocationKind.Slot)
                    {
                        string e = w.Id(m.ContainerId, "container id") ?? w.Id(m.SlotId, "slot id");
                        if (e != null)
                            return e;
                    }
                    else
                    {
                        return $"Unknown location kind {(byte)m.LocationKind}.";
                    }
                    w.Bool(m.IsInactive);
                    return null;

                case InventoryMessageKind.ItemGone:
                    w.U32(m.Handle);
                    return null;

                case InventoryMessageKind.MoveResult:
                    if (m.Unmet.Count > MaxUnmet)
                        return $"{m.Unmet.Count} unmet requirements; at most {MaxUnmet} fit.";
                    w.U16(m.Sequence);
                    w.U32(m.Handle);
                    w.U8((byte)m.Outcome);
                    w.U8((byte)m.Unmet.Count);
                    foreach (UnmetRequirement u in m.Unmet)
                    {
                        w.U8((byte)u.Kind);
                        w.I32(u.Required);
                        w.F64(u.Actual);
                    }
                    return null;

                default:
                    return $"Unknown message kind {(byte)m.Kind}.";
            }
        }

        private static string WriteSnapshot(ref Writer w, ItemSnapshot s)
        {
            if (s.Children.Count > 0)
                return $"Item '{s.BaseId}' has socketed items; socket contents aren't sent yet.";
            if (s.Mods.Count > MaxMods)
                return $"Item '{s.BaseId}' has {s.Mods.Count} mods; at most {MaxMods} fit.";
            if (s.ModCap < 0 || s.ModCap > byte.MaxValue)
                return $"Item '{s.BaseId}' has mod cap {s.ModCap}; it must be 0 to {byte.MaxValue}.";

            w.U8(s.Format);
            string e = w.Id(s.BaseId, "base id");
            if (e != null)
                return e;
            w.I32(s.ItemLevel);
            w.U8((byte)s.ModCap);
            w.Bool(s.IsIdentified);
            w.U8((byte)s.Rarity);
            w.U8((byte)s.Mods.Count);
            foreach (ModSnapshot mod in s.Mods)
            {
                if (mod.TierIndex < 0 || mod.TierIndex > byte.MaxValue)
                    return $"Mod '{mod.ModId}' on '{s.BaseId}' has tier index {mod.TierIndex}; it must be 0 to {byte.MaxValue}.";
                if (mod.Values.Count > MaxValuesPerMod)
                    return $"Mod '{mod.ModId}' on '{s.BaseId}' has {mod.Values.Count} values; at most {MaxValuesPerMod} fit.";
                e = w.Id(mod.ModId, "mod id");
                if (e != null)
                    return e;
                w.U8((byte)mod.TierIndex);
                w.U8((byte)mod.Values.Count);
                foreach (RolledValue v in mod.Values)
                {
                    w.F32(v.Low);
                    w.F32(v.High);
                }
            }
            w.U8(0); // children
            return null;
        }

        // --- decoding ---

        /// <summary>
        /// Reads one message from the first <paramref name="length"/> bytes of <paramref name="data"/>. False, with the
        /// reason, for anything malformed: an unknown kind, a truncated message, bytes left over, bad lengths or values.
        /// </summary>
        public static bool TryDecode(byte[] data, int length, out InventoryMessage message, out string error)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (length < 0 || length > data.Length)
                throw new ArgumentOutOfRangeException(nameof(length), length, "Length must be 0 to the array's length.");

            var r = new Reader(data, length);
            message = Read(ref r, out error);
            if (error == null && r.Failed)
                error = "The message ends too early.";
            if (error == null && r.Position != length)
                error = $"{length - r.Position} byte(s) left over after the message.";
            if (error != null)
                message = null;
            return error == null;
        }

        private static InventoryMessage Read(ref Reader r, out string error)
        {
            error = null;
            if (r.Remaining == 0)
            {
                error = "The message is empty.";
                return null;
            }
            byte kind = r.U8();
            switch ((InventoryMessageKind)kind)
            {
                case InventoryMessageKind.Reset:
                    return InventoryMessage.Reset();

                case InventoryMessageKind.ItemData:
                {
                    uint handle = r.U32();
                    ItemSnapshot snapshot = ReadSnapshot(ref r, out error);
                    return error == null && !r.Failed ? InventoryMessage.ItemData(handle, snapshot) : null;
                }

                case InventoryMessageKind.ItemPlaced:
                {
                    uint handle = r.U32();
                    byte where = r.U8();
                    if (r.Failed)
                        return null;
                    if (!Enum.IsDefined(typeof(ItemLocationKind), (ItemLocationKind)where))
                    {
                        error = $"Unknown location kind {where}.";
                        return null;
                    }
                    if ((ItemLocationKind)where == ItemLocationKind.Grid)
                    {
                        short x = r.I16(), y = r.I16();
                        bool inactive = r.Bool(out error);
                        return error == null && !r.Failed ? InventoryMessage.PlacedInGrid(handle, x, y, inactive) : null;
                    }
                    if ((ItemLocationKind)where == ItemLocationKind.Slot)
                    {
                        string containerId = r.Id(out error);
                        string slotId = error == null ? r.Id(out error) : null;
                        bool inactive = error == null && r.Bool(out error);
                        return error == null && !r.Failed ? InventoryMessage.PlacedInSlot(handle, containerId, slotId, inactive) : null;
                    }
                    // A kind added to ItemLocationKind without a layout here; the round-trip test catches this.
                    error = $"Location kind {(ItemLocationKind)where} has no wire layout.";
                    return null;
                }

                case InventoryMessageKind.ItemGone:
                    return InventoryMessage.Gone(r.U32());

                case InventoryMessageKind.MoveResult:
                {
                    ushort sequence = r.U16();
                    uint handle = r.U32();
                    byte outcome = r.U8();
                    byte count = r.U8();
                    if (r.Failed)
                        return null;
                    if (!Enum.IsDefined(typeof(MoveOutcome), (MoveOutcome)outcome))
                    {
                        error = $"Unknown move outcome {outcome}.";
                        return null;
                    }
                    if (count > MaxUnmet)
                    {
                        error = $"{count} unmet requirements; at most {MaxUnmet} fit.";
                        return null;
                    }
                    var unmet = new UnmetRequirement[count];
                    for (int i = 0; i < count; i++)
                    {
                        byte k = r.U8();
                        int required = r.I32();
                        double actual = r.F64();
                        if (r.Failed)
                            return null;
                        if (!Enum.IsDefined(typeof(RequirementKind), (RequirementKind)k))
                        {
                            error = $"Unknown requirement kind {k}.";
                            return null;
                        }
                        unmet[i] = new UnmetRequirement((RequirementKind)k, required, actual);
                    }
                    return InventoryMessage.MoveResult(sequence, handle, (MoveOutcome)outcome, unmet);
                }

                default:
                    error = $"Unknown message kind {kind}.";
                    return null;
            }
        }

        private static ItemSnapshot ReadSnapshot(ref Reader r, out string error)
        {
            byte format = r.U8();
            string baseId = r.Id(out error);
            if (error != null)
                return null;
            int itemLevel = r.I32();
            byte modCap = r.U8();
            bool identified = r.Bool(out error);
            if (error != null)
                return null;
            byte rarity = r.U8();
            byte modCount = r.U8();
            if (r.Failed)
                return null;
            if (!Enum.IsDefined(typeof(ItemRarity), (ItemRarity)rarity))
            {
                error = $"Unknown rarity {rarity}.";
                return null;
            }
            if (modCount > MaxMods)
            {
                error = $"{modCount} mods; at most {MaxMods} fit.";
                return null;
            }

            var mods = new List<ModSnapshot>(modCount);
            for (int i = 0; i < modCount; i++)
            {
                string modId = r.Id(out error);
                if (error != null)
                    return null;
                byte tier = r.U8();
                byte valueCount = r.U8();
                if (r.Failed)
                    return null;
                if (valueCount > MaxValuesPerMod)
                {
                    error = $"Mod '{modId}' has {valueCount} values; at most {MaxValuesPerMod} fit.";
                    return null;
                }
                var values = new RolledValue[valueCount];
                for (int k = 0; k < valueCount; k++)
                    values[k] = new RolledValue(r.F32(), r.F32());
                mods.Add(new ModSnapshot(modId, tier, values));
            }

            byte children = r.U8();
            if (r.Failed)
                return null;
            if (children != 0)
            {
                error = $"{children} socketed item(s); socket contents aren't read yet.";
                return null;
            }
            return new ItemSnapshot(baseId, itemLevel, modCap, identified, (ItemRarity)rarity, mods, null, format);
        }

        // --- byte helpers ---

        private struct Writer
        {
            private readonly byte[] _buffer;
            public int Position;
            public bool Overflowed;

            public Writer(byte[] buffer)
            {
                _buffer = buffer;
                Position = 0;
                Overflowed = false;
            }

            private bool Room(int bytes)
            {
                if (Position + bytes > MaxPayload)
                {
                    Overflowed = true;
                    return false;
                }
                return true;
            }

            public void U8(byte v)
            {
                if (Room(1))
                    _buffer[Position++] = v;
            }

            public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);

            public void U16(ushort v)
            {
                if (!Room(2))
                    return;
                _buffer[Position++] = (byte)v;
                _buffer[Position++] = (byte)(v >> 8);
            }

            public void I16(short v) => U16(unchecked((ushort)v));

            public void U32(uint v)
            {
                if (!Room(4))
                    return;
                for (int i = 0; i < 4; i++)
                    _buffer[Position++] = (byte)(v >> (8 * i));
            }

            public void I32(int v) => U32(unchecked((uint)v));

            public void F32(float v) => I32(BitConverter.SingleToInt32Bits(v));

            public void F64(double v)
            {
                ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(v));
                if (!Room(8))
                    return;
                for (int i = 0; i < 8; i++)
                    _buffer[Position++] = (byte)(bits >> (8 * i));
            }

            /// <summary>Writes an id; returns why it can't be written, or null.</summary>
            public string Id(string id, string what)
            {
                if (id == null)
                    return $"The {what} is missing.";
                int bytes;
                try
                {
                    bytes = Utf8.GetByteCount(id);
                }
                catch (ArgumentException) // EncoderFallbackException: a lone surrogate
                {
                    return $"The {what} isn't valid text.";
                }
                if (bytes > MaxIdBytes)
                    return $"The {what} '{id}' takes {bytes} bytes; at most {MaxIdBytes} fit.";
                if (!Room(1 + bytes))
                    return null; // Overflowed is set; TryEncode reports it
                _buffer[Position++] = (byte)bytes;
                Position += Utf8.GetBytes(id, 0, id.Length, _buffer, Position);
                return null;
            }
        }

        private struct Reader
        {
            private readonly byte[] _data;
            private readonly int _length;
            public int Position;
            public bool Failed;

            public Reader(byte[] data, int length)
            {
                _data = data;
                _length = length;
                Position = 0;
                Failed = false;
            }

            public int Remaining => _length - Position;

            private bool Has(int bytes)
            {
                if (Failed || Position + bytes > _length)
                {
                    Failed = true;
                    return false;
                }
                return true;
            }

            public byte U8() => Has(1) ? _data[Position++] : (byte)0;

            public bool Bool(out string error)
            {
                byte b = U8();
                error = b > 1 && !Failed ? $"A boolean byte holds {b}." : null;
                return b == 1;
            }

            public ushort U16()
            {
                if (!Has(2))
                    return 0;
                ushort v = (ushort)(_data[Position] | (_data[Position + 1] << 8));
                Position += 2;
                return v;
            }

            public short I16() => unchecked((short)U16());

            public uint U32()
            {
                if (!Has(4))
                    return 0;
                uint v = 0;
                for (int i = 0; i < 4; i++)
                    v |= (uint)_data[Position++] << (8 * i);
                return v;
            }

            public int I32() => unchecked((int)U32());

            public float F32() => BitConverter.Int32BitsToSingle(I32());

            public double F64()
            {
                if (!Has(8))
                    return 0;
                ulong v = 0;
                for (int i = 0; i < 8; i++)
                    v |= (ulong)_data[Position++] << (8 * i);
                return BitConverter.Int64BitsToDouble(unchecked((long)v));
            }

            /// <summary>Reads an id; sets <paramref name="error"/> for a bad length or bad UTF-8.</summary>
            public string Id(out string error)
            {
                error = null;
                byte bytes = U8();
                if (Failed)
                    return null;
                if (bytes > MaxIdBytes)
                {
                    error = $"An id claims {bytes} bytes; at most {MaxIdBytes} fit.";
                    return null;
                }
                if (!Has(bytes))
                    return null;
                try
                {
                    string id = Utf8.GetString(_data, Position, bytes);
                    Position += bytes;
                    return id;
                }
                catch (ArgumentException) // DecoderFallbackException: not UTF-8
                {
                    error = "An id isn't valid UTF-8.";
                    return null;
                }
            }
        }
    }
}
