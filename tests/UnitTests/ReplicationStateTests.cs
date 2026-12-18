using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Replication;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистого ядра репликации состояний: поля, дельты, форвардинг, интерполяция, группы.
/// </summary>
public class ReplicationStateTests
{
    private enum Mood
    {
        Angry = -2,
        Calm = 0,
        Cheerful = 3,
    }

    private readonly record struct Vec3(float X, float Y, float Z);

    private sealed class Vec3Serializer : IStateDataSerializer<Vec3>
    {
        public string SchemaId => "vec3-f32-v1";

        public void Write(StateWriter writer, Vec3 value)
        {
            writer.WriteFloat32(value.X);
            writer.WriteFloat32(value.Y);
            writer.WriteFloat32(value.Z);
        }

        public Vec3 Read(ref StateReader reader)
            => new(reader.ReadFloat32(), reader.ReadFloat32(), reader.ReadFloat32());
    }

    // ---------- 1. Значения и клампы ----------

    [Fact]
    public void Values_ClampExactlyAsPrototype()
    {
        var state = new SyncStateSet();
        Int8Field i8 = state.AddInt8("i8");
        i8.Set(1000);
        Assert.Equal((sbyte)127, i8.Value);
        Assert.True(i8.IsDirty);

        // Повторная установка того же значения не должна помечать поле изменённым.
        state.ClearDirtyMarks();
        i8.Set(127);
        Assert.False(i8.IsDirty);

        i8.Set(-1000);
        Assert.Equal((sbyte)-128, i8.Value);

        Int16Field i16 = state.AddInt16("i16");
        i16.Set(40000);
        Assert.Equal((short)32767, i16.Value);
        i16.Set(-40000);
        Assert.Equal((short)-32768, i16.Value);

        UInt8Field u8 = state.AddUInt8("u8");
        u8.Set(300);
        Assert.Equal((byte)255, u8.Value);
        u8.Set(-5);
        Assert.Equal((byte)0, u8.Value);

        UInt16Field u16 = state.AddUInt16("u16");
        u16.Set(70000);
        Assert.Equal((ushort)65535, u16.Value);
        u16.Set(-1);
        Assert.Equal((ushort)0, u16.Value);

        Normalized8Field n8 = state.AddNormalized8("n8");
        n8.Set(2f);
        Assert.Equal(1f, n8.Value);
        Assert.Equal(255, (int)n8.RawValue);
        n8.Set(-2f);
        Assert.Equal(0f, n8.Value);
        Assert.Equal(0, (int)n8.RawValue);

        Normalized16Field n16 = state.AddNormalized16("n16");
        n16.Set(3f);
        Assert.Equal(65535, (int)n16.RawValue);
        n16.Set(-1f);
        Assert.Equal(0, (int)n16.RawValue);

        Fixed8Field f8 = state.AddFixed8("f8");
        f8.Set(1e9);
        Assert.Equal(Fixed8Field.MaxValue, f8.Value, 12);
        f8.Set(-1e9);
        Assert.Equal(Fixed8Field.MinValue, f8.Value, 12);

        Fixed16Field f16 = state.AddFixed16("f16");
        f16.Set(1e9);
        Assert.Equal(Fixed16Field.MaxValue, f16.Value, 6);
        f16.Set(-1e9);
        Assert.Equal(Fixed16Field.MinValue, f16.Value, 6);
    }

    [Fact]
    public void VarFields_AreNotClamped()
    {
        SyncStateSet master = CreateVarState();
        VarIntField varInt = master.Field<VarIntField>("vari");
        VarUIntField varUInt = master.Field<VarUIntField>("varu");
        VarFixedField varFixed = master.Field<VarFixedField>("varfix");

        varInt.Set(int.MinValue);
        varUInt.Set(uint.MaxValue);
        varFixed.Set(-3.5);

        Assert.Equal(int.MinValue, varInt.Value);
        Assert.Equal(uint.MaxValue, varUInt.Value);
        Assert.Equal(-3.5, varFixed.Value);

        SyncStateSet slave = CreateVarState();
        slave.ReadFullPacket(master.WriteFullPacket());
        Assert.Equal(int.MinValue, slave.Field<VarIntField>("vari").Value);
        Assert.Equal(uint.MaxValue, slave.Field<VarUIntField>("varu").Value);
        Assert.Equal(-3.5, slave.Field<VarFixedField>("varfix").Value);
    }

    [Fact]
    public void DataRounding_RoundsQuantizedFieldsAsDocumented()
    {
        var state = new SyncStateSet();
        Normalized8Field n8 = state.AddNormalized8("n8");
        Normalized16Field n16 = state.AddNormalized16("n16");
        Fixed8Field f8 = state.AddFixed8("f8");
        Fixed16Field f16 = state.AddFixed16("f16");

        n8.Set(0.5f);
        Assert.Equal(128, (int)n8.RawValue);
        Assert.Equal(128f / 255f, n8.Value, 6);

        n16.Set(0.5f);
        Assert.Equal(32768, (int)n16.RawValue);

        f8.Set(1.0);
        Assert.Equal(256, (int)f8.RawValue);
        Assert.Equal(1.0, f8.Value);

        // 0.001 * 256 = 0.256 → 0; 0.002 * 256 = 0.512 → 1 (округление «от нуля», не банковское).
        f8.Set(0.001);
        Assert.Equal(0, (int)f8.RawValue);
        f8.Set(0.002);
        Assert.Equal(1, (int)f8.RawValue);

        f16.Set(1.0 / 3.0);
        Assert.Equal(21845, f16.RawValue);
        Assert.Equal(21845 / 65536.0, f16.Value, 12);
    }

    [Fact]
    public void SizeField_EncodesNPosAsZero()
    {
        var state = new SyncStateSet();
        SizeField size = state.AddSize("size");
        var writer = new StateWriter();

        state.WriteValues(writer);
        Assert.Equal(new byte[] { 0x00 }, writer.ToArray());

        size.Set(0);
        writer.Clear();
        state.WriteValues(writer);
        Assert.Equal(new byte[] { 0x01 }, writer.ToArray());

        size.Set(StateFormat.NPos);
        writer.Clear();
        state.WriteValues(writer);
        Assert.Equal(new byte[] { 0x00 }, writer.ToArray());

        size.Set(uint.MaxValue - 1);
        writer.Clear();
        state.WriteValues(writer);
        var reader = new StateReader(writer.ToArray());
        Assert.Equal(uint.MaxValue - 1, reader.ReadSize());
    }

    // ---------- 2. Все типы, мастер/слейв ----------

    [Fact]
    public void AllTypes_FullPacketRoundTrips()
    {
        SyncStateSet master = WithFilledValues();
        SyncStateSet slave = CreateSyncState();
        Assert.Equal(master.Digest, slave.Digest);

        byte[] packet = master.WriteFullPacket();
        slave.ReadFullPacket(packet);

        AssertSameValues(master, slave);
        Assert.Equal(-12, (int)slave.Field<Int8Field>("i8").Value);
        Assert.Equal("Дарк Спейс", slave.Field<StringField>("name").Value);
        Assert.Equal(Mood.Cheerful, slave.Field<EnumField<Mood>>("mood").Value);
        Assert.Equal(new Vec3(1.5f, -2.5f, 0.125f), slave.Field<DataField<Vec3>>("vec").Value);
    }

    [Fact]
    public void MasterSlave_DeltaCarriesOnlyChangedFields()
    {
        SyncStateSet master = CreateSyncState();
        SyncStateSet slave = CreateSyncState();

        master.Field<Int16Field>("i16").Set(-77);
        master.Field<StringField>("name").Set("ok");
        Assert.True(master.HasDelta());

        byte[] packet = master.WriteDeltaPacket();

        // i16 (индекс 1 → код 2): 1 байт кода + 2 байта значения; name (индекс 17 → код 18): 1 + 1 + 2.
        Assert.Equal(7, packet.Length);
        Assert.False(master.HasDelta());

        slave.ReadDeltaPacket(packet);
        Assert.Equal((short)-77, slave.Field<Int16Field>("i16").Value);
        Assert.Equal("ok", slave.Field<StringField>("name").Value);

        // Полный пакет кратно больше: дельта реально экономит трафик.
        Assert.True(packet.Length * 3 < master.WriteFullPacket().Length);
    }

    [Fact]
    public void ReadFull_WithWrongDigest_Throws()
    {
        var narrow = new SyncStateSet();
        narrow.AddInt8("value");
        var wide = new SyncStateSet();
        wide.AddInt16("value");

        byte[] packet = wide.WriteFullPacket();
        Assert.NotEqual(narrow.Digest, wide.Digest);
        Assert.Throws<InvalidDataException>(() => narrow.ReadFullPacket(packet));
    }

    [Fact]
    public void ReadFull_TruncatedPacket_Throws()
    {
        SyncStateSet master = WithFilledValues();
        SyncStateSet slave = CreateSyncState();
        byte[] packet = master.WriteFullPacket();

        Assert.Throws<InvalidDataException>(() => slave.ReadFullPacket(packet.AsSpan(0, packet.Length - 1)));
    }

    [Fact]
    public void EmptyStates_FullPacketIsJustDigest()
    {
        var empty = new SyncStateSet();
        byte[] packet = empty.WriteFullPacket();
        Assert.Equal(4, packet.Length);

        var other = new SyncStateSet();
        other.ReadFullPacket(packet);
        Assert.Equal(empty.Digest, other.Digest);

        // Пустой пакет содержит только digest: полное состояние с полями его не примет.
        SyncStateSet filled = CreateSyncState();
        Assert.Throws<InvalidDataException>(() => filled.ReadFullPacket(packet));
    }

    [Fact]
    public void DeltaPacket_WithUnknownIndex_Throws()
    {
        var state = new SyncStateSet();
        state.AddInt8("a");
        state.AddInt8("b");

        Assert.Throws<InvalidDataException>(() => state.ReadDeltaPacket(new byte[] { 0x09, 0x01 }));
        Assert.Throws<InvalidDataException>(() => state.ReadDeltaPacket(new byte[] { 0x00 }));
    }

    [Fact]
    public void DeltaStream_WithoutTerminator_Throws()
    {
        var state = new SyncStateSet();
        state.AddInt8("a");

        var writer = new StateWriter();
        writer.WriteVarUInt(1);
        writer.WriteInt8(5);
        byte[] bytes = writer.ToArray();
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new StateReader(bytes);
            state.ReadDelta(ref reader);
        });
    }

    [Fact]
    public void Writer_Overflow_ThrowsWithLimit()
    {
        var state = new SyncStateSet();
        StringField name = state.AddString("name");
        name.Set(new string('x', 500));

        var writer = new StateWriter(64);
        StatePacketOverflowException error = Assert.Throws<StatePacketOverflowException>(
            () => state.WriteFull(writer));
        Assert.Equal(64, error.MaxBytes);
        Assert.True(error.RequestedBytes > error.MaxBytes);
    }

    // ---------- 3. Кодек ----------

    [Fact]
    public void Vlq_UsesBigEndianBitOrder()
    {
        var writer = new StateWriter();
        writer.WriteVarUInt(300);
        Assert.Equal(new byte[] { 0x82, 0x2C }, writer.ToArray());

        writer.Clear();
        writer.WriteVarUInt(0);
        Assert.Equal(new byte[] { 0x00 }, writer.ToArray());

        writer.Clear();
        writer.WriteVarUInt(127);
        Assert.Equal(new byte[] { 0x7F }, writer.ToArray());

        writer.Clear();
        writer.WriteVarUInt(128);
        Assert.Equal(new byte[] { 0x81, 0x00 }, writer.ToArray());
    }

    [Fact]
    public void Vlq_RoundTripsExtremes()
    {
        uint[] values = { 0u, 1u, 127u, 128u, 16_383u, 16_384u, 1_000_000u, uint.MaxValue };
        foreach (uint value in values)
        {
            var writer = new StateWriter();
            writer.WriteVarUInt(value);
            var reader = new StateReader(writer.ToArray());
            Assert.Equal(value, reader.ReadVarUInt());
            Assert.True(reader.End);
        }

        int[] signed = { 0, 1, -1, 300, -300, int.MaxValue, int.MinValue };
        foreach (int value in signed)
        {
            var writer = new StateWriter();
            writer.WriteVarInt(value);
            var reader = new StateReader(writer.ToArray());
            Assert.Equal(value, reader.ReadVarInt());
        }

        // 64-битный VLQ: 10 групп, старшая группа первой — граница формата.
        var longWriter = new StateWriter();
        longWriter.WriteVLQ(ulong.MaxValue);
        Assert.Equal(10, longWriter.Length);
        var longReader = new StateReader(longWriter.ToArray());
        Assert.Equal(ulong.MaxValue, longReader.ReadVLQ());
    }

    [Fact]
    public void Vlq_OverlongEncoding_Throws()
    {
        byte[] overlong = { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 };
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new StateReader(overlong);
            reader.ReadVLQ();
        });
    }

    [Fact]
    public void FixedWidth_IsLittleEndian()
    {
        var writer = new StateWriter();
        writer.WriteFloat32(1f);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x80, 0x3F }, writer.ToArray());

        writer.Clear();
        writer.WriteDouble(1.0);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF0, 0x3F }, writer.ToArray());

        writer.Clear();
        writer.WriteInt16(-2);
        Assert.Equal(new byte[] { 0xFE, 0xFF }, writer.ToArray());

        writer.Clear();
        writer.WriteUInt32(0x01020304);
        Assert.Equal(new byte[] { 0x04, 0x03, 0x02, 0x01 }, writer.ToArray());
    }

    [Fact]
    public void Strings_AreStrictUtf8()
    {
        var writer = new StateWriter();
        writer.WriteString("Я");
        Assert.Equal(new byte[] { 0x02, 0xD0, 0xAF }, writer.ToArray());

        var reader = new StateReader(writer.ToArray());
        Assert.Equal("Я", reader.ReadString());

        Assert.Throws<InvalidDataException>(() => { var bad = new StateReader(new byte[] { 0x01, 0xFF }); bad.ReadString(); });
        Assert.Throws<InvalidDataException>(() => { var bad = new StateReader(new byte[] { 0x05, 0x01 }); bad.ReadString(); });
    }

    [Fact]
    public void Reader_OutOfBounds_Throws()
    {
        Assert.Throws<InvalidDataException>(() =>
        {
            var reader = new StateReader(new byte[] { 0x01 });
            reader.ReadUInt32();
        });
    }

    // ---------- 4. Форвардинг ----------

    [Fact]
    public void Forwarding_SyncStateCopiesDeltaIntoTarget()
    {
        SyncStateSet source = CreateSyncState();
        SyncStateSet relay = CreateSyncState();
        SyncStateSet target = CreateSyncState();

        source.Field<Int16Field>("i16").Set(4242);
        source.Field<Fixed16Field>("fix16").Set(-7.25);
        source.Field<EventField>("evt").Trigger(2);
        source.Field<StringField>("name").Set("дверь-7");
        byte[] packet = source.WriteDeltaPacket();

        var reader = new StateReader(packet);
        relay.ForwardDelta(ref reader, target);
        Assert.True(reader.End);

        AssertSameValues(source, target);

        // Ретранслятор не искажает байты: цель отдаёт тот же дельта-пакет.
        Assert.Equal(packet, target.WriteDeltaPacket());
    }

    [Fact]
    public void Forwarding_StepStateCopiesDeltaIntoTarget()
    {
        StepStateSet source = CreateStepState();
        StepStateSet relay = CreateStepState();
        StepStateSet target = CreateStepState();

        source.UpdateStep(12);
        source.Field<Int16Field>("hp").Set(88);
        source.Field<Float32Field>("x").Set(1.5f);
        source.Field<BoolField>("alive").Set(true);
        byte[] packet = source.WriteDeltaPacket(0);

        var reader = new StateReader(packet);
        relay.ForwardDelta(ref reader, target);

        AssertSameValues(source, target);
        Assert.Equal(packet, target.WriteDeltaPacket(0));
    }

    [Fact]
    public void Forwarding_WithDifferentSchema_Throws()
    {
        SyncStateSet source = CreateSyncState();
        var target = new SyncStateSet();
        target.AddInt8("other");

        var writer = new StateWriter();
        source.WriteDelta(writer);
        byte[] bytes = writer.ToArray();
        Assert.Throws<InvalidOperationException>(() =>
        {
            var reader = new StateReader(bytes);
            source.ForwardDelta(ref reader, target);
        });
    }

    [Fact]
    public void Forwarding_IntoSelf_Throws()
    {
        SyncStateSet source = CreateSyncState();
        var writer = new StateWriter();
        source.WriteDelta(writer);
        byte[] bytes = writer.ToArray();
        Assert.Throws<ArgumentException>(() =>
        {
            var reader = new StateReader(bytes);
            source.ForwardDelta(ref reader, source);
        });
    }

    // ---------- 5. События ----------

    [Fact]
    public void EventTest_CountsOccurrencesAcrossDeltas()
    {
        SyncStateSet master = CreateSyncState();
        SyncStateSet slave = CreateSyncState();
        EventField masterEvent = master.Field<EventField>("evt");
        EventField slaveEvent = slave.Field<EventField>("evt");

        masterEvent.Trigger();
        masterEvent.Trigger();
        Assert.Equal(2u, masterEvent.Occurrences);

        slave.ReadDeltaPacket(master.WriteDeltaPacket());
        Assert.Equal(2u, slaveEvent.Pull());
        Assert.Equal(0u, slaveEvent.Pull());

        // Пакет без изменений событий не несёт.
        byte[] empty = master.WriteDeltaPacket();
        Assert.Empty(empty);
        slave.ReadDeltaPacket(empty);
        Assert.Equal(0u, slaveEvent.Pull());

        // Новый триггер уходит ровно в одном дельта-пакете.
        masterEvent.Trigger();
        byte[] packet = master.WriteDeltaPacket();
        Assert.False(master.HasDelta());
        slave.ReadDeltaPacket(packet);
        Assert.Equal(1u, slaveEvent.Pull());
        Assert.Equal(0u, slaveEvent.Pull());

        // Ignore выбрасывает накопленное без обработки.
        slaveEvent.Trigger(5);
        slaveEvent.Ignore();
        Assert.Equal(0u, slaveEvent.Pull());

        // Pull на мастере тоже гасит изменение: событие не уйдёт.
        masterEvent.Trigger(3);
        Assert.Equal(6u, masterEvent.Pull());
        Assert.False(master.HasDelta());
    }

    [Fact]
    public void EventTest_TriggerSaturatesAtUIntMax()
    {
        var state = new SyncStateSet();
        EventField field = state.AddEvent("evt");
        field.Trigger(uint.MaxValue);
        field.Trigger();
        Assert.Equal(uint.MaxValue, field.Occurrences);
    }

    // ---------- 6. Шаги и сбросы ----------

    [Fact]
    public void StepState_StepCannotDecrease()
    {
        var state = new StepStateSet();
        state.UpdateStep(5);
        Assert.Equal(5u, state.Step);
        Assert.Throws<ArgumentOutOfRangeException>(() => state.UpdateStep(4));
        Assert.Equal(5u, state.Step);

        state.UpdateStep(5);
        state.UpdateStep(9);
        Assert.Equal(9u, state.Step);
    }

    [Fact]
    public void StepState_HasDeltaRespectsBaseline()
    {
        var state = new StepStateSet();
        state.AddInt16("hp");
        state.UpdateStep(10);
        state.Field<Int16Field>("hp").Set(60);

        Assert.True(state.HasDelta(9));
        Assert.True(state.HasDelta(10));
        Assert.False(state.HasDelta(11));

        byte[] packet = state.WriteDeltaPacket(10);
        Assert.False(state.HasDelta(10));
        Assert.True(packet.Length > 0);
    }

    [Fact]
    public void StepState_WriteDeltaUsesTerminator()
    {
        StepStateSet master = CreateStepState();
        master.UpdateStep(3);
        master.Field<Int16Field>("hp").Set(5);

        var writer = new StateWriter();
        master.WriteDelta(writer, 0);
        byte[] bytes = writer.ToArray();
        Assert.Equal(0, bytes[^1]);

        StepStateSet slave = CreateStepState();
        var reader = new StateReader(bytes);
        slave.ReadDelta(ref reader);
        Assert.Equal((short)5, slave.Field<Int16Field>("hp").Value);
    }

    [Fact]
    public void Resetting_ClearsValuesAndDirtyMarks()
    {
        SyncStateSet sync = WithFilledValues();
        sync.Reset();
        Assert.Equal(0u, sync.Step);
        Assert.False(sync.HasDelta());
        Assert.Equal((short)0, sync.Field<Int16Field>("i16").Value);
        Assert.Equal(string.Empty, sync.Field<StringField>("name").Value);
        Assert.Equal(StateFormat.NPos, sync.Field<SizeField>("size").Value);
        Assert.Equal(0u, sync.Field<EventField>("evt").Occurrences);

        StepStateSet steps = CreateStepState();
        steps.UpdateStep(40);
        steps.Field<Int16Field>("hp").Set(11);
        steps.ResetStep();
        Assert.Equal(0u, steps.Step);
        Assert.True(steps.HasDelta(0));

        steps.Reset();
        Assert.Equal(0u, steps.Step);
        Assert.False(steps.HasDelta(0));
    }

    [Fact]
    public void Resetting_ClearFieldsChangesDigest()
    {
        SyncStateSet state = CreateSyncState();
        uint before = state.Digest;
        state.ClearFields();
        Assert.Equal(0, state.FieldCount);
        Assert.NotEqual(before, state.Digest);
        Assert.Equal(new SyncStateSet().Digest, state.Digest);
    }

    [Fact]
    public void SyncState_AutoIncrementsStepOnDelta()
    {
        var state = CreateSyncState();
        Assert.Equal(0u, state.Step);
        state.WriteDeltaPacket();
        Assert.Equal(1u, state.Step);
        state.ReadDeltaPacket(Array.Empty<byte>());
        Assert.Equal(2u, state.Step);
        Assert.Equal(3u, state.AdvanceStep());
    }

    // ---------- 7. Изоляция и схема ----------

    [Fact]
    public void IsolatedSetGet_StatesDoNotShareFields()
    {
        var first = new SyncStateSet();
        var second = new SyncStateSet();
        first.AddInt16("hp").Set(10);
        second.AddInt16("hp").Set(20);

        Assert.Equal((short)10, first.Field<Int16Field>("hp").Value);
        Assert.Equal((short)20, second.Field<Int16Field>("hp").Value);

        second.ClearDirtyMarks();
        first.Field<Int16Field>("hp").Set(11);
        Assert.Equal((short)20, second.Field<Int16Field>("hp").Value);
        Assert.True(first.HasDelta());
        Assert.False(second.HasDelta());

        Assert.Throws<InvalidOperationException>(() => first.Field<Float32Field>("hp"));
        Assert.Throws<KeyNotFoundException>(() => first.GetField("nope"));
        Assert.Throws<ArgumentException>(() => first.AddInt8("hp"));
        Assert.Throws<ArgumentException>(() => first.AddInt8(" "));
    }

    [Fact]
    public void HashMatching_DigestDependsOnSchema()
    {
        Assert.Equal(CreateSyncState().Digest, CreateSyncState().Digest);

        var reordered = new SyncStateSet();
        reordered.AddInt16("i16");
        reordered.AddInt8("i8");
        Assert.NotEqual(CreateSyncState().Digest, reordered.Digest);

        var retyped = new SyncStateSet();
        retyped.AddInt16("i8");
        Assert.NotEqual(new SyncStateSet().Digest, retyped.Digest);

        uint baseFirst = new VarFixedField("varfix", 256.0).Digest;
        uint baseSecond = new VarFixedField("varfix", 512.0).Digest;
        Assert.NotEqual(baseFirst, baseSecond);

        Assert.NotEqual(new Int8Field("a").Digest, new UInt8Field("a").Digest);
        Assert.NotEqual(new Int8Field("a").Digest, new Int8Field("b").Digest);
        Assert.NotEqual(new Float32Field("a").Digest, new Fixed8Field("a").Digest);
    }

    // ---------- 8. Интерполяция ----------

    [Fact]
    public void Interpolation_FivePointsProducesSmoothValues()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp);
        for (uint step = 0; step < 5; step++)
        {
            Assert.True(stream.Add(step, step));
        }

        Assert.Equal(5, stream.Count);
        Assert.Equal(0u, stream.FirstStep);
        Assert.Equal(4u, stream.LastStep);

        Assert.True(stream.TrySample(1.5, out float a));
        Assert.Equal(1.5f, a, 5);
        Assert.True(stream.TrySample(2.0, out float b));
        Assert.Equal(2.0f, b, 5);
        Assert.True(stream.TrySample(2.5, out float c));
        Assert.Equal(2.5f, c, 5);
        Assert.True(stream.TrySample(0.0, out float start));
        Assert.Equal(0f, start, 5);
        Assert.True(stream.TrySample(1.25, out float quarter));
        Assert.Equal(1.25f, quarter, 5);
    }

    [Fact]
    public void Interpolation_ExactTakesPreviousPoint()
    {
        var stream = new StepStream<float>(StepInterpolation.Exact);
        stream.Add(0, 10f);
        stream.Add(10, 20f);

        Assert.True(stream.TrySample(9.9, out float value));
        Assert.Equal(10f, value);
        Assert.True(stream.TrySample(10.0, out float exact));
        Assert.Equal(20f, exact);
    }

    [Fact]
    public void Interpolation_AngleTakesShortestArc()
    {
        var stream = new StepStream<float>(StepInterpolation.AngleLerpDegrees);
        stream.Add(0, 350f);
        stream.Add(10, 10f);

        Assert.True(stream.TrySample(5, out float middle));
        Assert.Equal(0f, middle, 4);

        Assert.Equal(0f, StepInterpolation.AngleLerpDegrees(350f, 10f, 0.5), 4);
        Assert.Equal(355f, StepInterpolation.AngleLerpDegrees(350f, 10f, 0.25), 4);
        Assert.Equal(45f, StepInterpolation.AngleLerpDegrees(0f, 90f, 0.5), 4);

        float radians = StepInterpolation.AngleLerpRadians(
            (float)(350.0 * Math.PI / 180.0),
            (float)(10.0 * Math.PI / 180.0),
            0.5);
        Assert.Equal(0f, radians, 4);
    }

    [Fact]
    public void Interpolation_ExtrapolatesWithinHorizonOnly()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp, capacity: 4, maxExtrapolationSteps: 2);
        stream.Add(0, 0f);
        stream.Add(1, 1f);

        Assert.True(stream.TrySample(2.0, out float inside));
        Assert.Equal(2f, inside, 5);

        // За горизонтом (1 + 2 шага) значение замирает.
        Assert.True(stream.TrySample(10.0, out float clamped));
        Assert.Equal(3f, clamped, 5);

        stream.MaxExtrapolationSteps = 0;
        Assert.True(stream.TrySample(10.0, out float frozen));
        Assert.Equal(1f, frozen, 5);
    }

    [Fact]
    public void Interpolation_HeartbeatStopsExtrapolation()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp, capacity: 8, maxExtrapolationSteps: 100)
        {
            HeartbeatTimeoutSteps = 5,
        };
        stream.Add(0, 0f);
        stream.Add(1, 10f);
        stream.Heartbeat(1);

        Assert.True(stream.IsAlive(6));
        Assert.True(stream.TrySample(4.0, out float alive));
        Assert.Equal(40f, alive, 4);

        Assert.False(stream.IsAlive(7));
        Assert.True(stream.TrySample(10.0, out float dead));
        Assert.Equal(10f, dead, 5);
    }

    [Fact]
    public void Interpolation_TransmissionWeighting()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp);
        Assert.True(stream.Add(0, 10, 0f));
        Assert.True(stream.Add(10, 20, 10f));

        Assert.True(stream.TrySampleByTransmission(15, out float half));
        Assert.Equal(5f, half, 5);
        Assert.True(stream.TrySampleByTransmission(19, out float near));
        Assert.Equal(9f, near, 5);
        Assert.True(stream.TrySampleByTransmission(99, out float edge));
        Assert.Equal(10f, edge, 5);
    }

    [Fact]
    public void Interpolation_IgnoresStalePointsAndEmptyStream()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp);
        Assert.False(stream.TrySample(1.0, out _));
        Assert.Equal(1.5f, stream.Sample(1.0, 1.5f));

        Assert.True(stream.Add(10, 1f));
        Assert.False(stream.Add(10, 2f));
        Assert.False(stream.Add(9, 2f));
        Assert.Equal(1, stream.Count);

        stream.Clear();
        Assert.Equal(0, stream.Count);
        Assert.False(stream.TrySample(1.0, out _));
    }

    [Fact]
    public void Interpolation_BufferRespectsCapacity()
    {
        var stream = new StepStream<float>(StepInterpolation.Lerp, capacity: 4);
        for (uint step = 0; step < 10; step++)
        {
            stream.Add(step, step);
        }

        Assert.Equal(4, stream.Count);
        Assert.Equal(6u, stream.FirstStep);
        Assert.Equal(9u, stream.LastStep);
    }

    // ---------- 9. Группы элементов (NetStepElements) ----------

    [Fact]
    public void NetStepElements_AddUpdateRemoveRoundTrip()
    {
        StepElementGroup master = CreateElementGroup();
        StepElementGroup slave = CreateElementGroup();
        Assert.Equal(master.ElementDigest, slave.ElementDigest);

        master.UpdateStep(1);
        Assert.True(master.Add(7, state =>
        {
            state.Field<UInt16Field>("kind").Set(3);
            state.Field<Float32Field>("x").Set(10f);
            state.Field<Float32Field>("y").Set(20f);
        }));
        Assert.True(master.Add(9, state =>
        {
            state.Field<UInt16Field>("kind").Set(1);
            state.Field<Float32Field>("x").Set(-1f);
        }));
        Assert.False(master.Add(7));
        Assert.Equal(2, master.Count);
        Assert.True(master.HasDelta());

        slave.ReadDeltaPacket(master.WriteDeltaPacket());
        Assert.Equal(2, slave.Count);
        Assert.Equal((ushort)3, slave[7].Field<UInt16Field>("kind").Value);
        Assert.Equal(10f, slave[7].Field<Float32Field>("x").Value);
        Assert.Equal(20f, slave[7].Field<Float32Field>("y").Value);
        Assert.Equal(-1f, slave[9].Field<Float32Field>("x").Value);
        Assert.False(master.HasDelta());

        // Обновление: только изменённые поля.
        master.UpdateStep(2);
        master[7].Field<Float32Field>("x").Set(11f);
        byte[] update = master.WriteDeltaPacket();
        Assert.Equal(10, update.Length);
        slave.ReadDeltaPacket(update);
        Assert.Equal(11f, slave[7].Field<Float32Field>("x").Value);
        Assert.Equal(20f, slave[7].Field<Float32Field>("y").Value);
        Assert.Equal((ushort)3, slave[7].Field<UInt16Field>("kind").Value);

        // Удаление.
        master.UpdateStep(3);
        Assert.True(master.Remove(9));
        Assert.False(master.Remove(9));
        slave.ReadDeltaPacket(master.WriteDeltaPacket());
        Assert.Equal(1, slave.Count);
        Assert.False(slave.Contains(9));
        Assert.True(slave.Contains(7));

        Assert.Throws<KeyNotFoundException>(() => slave[9]);
        Assert.Throws<ArgumentOutOfRangeException>(() => master.UpdateStep(2));
    }

    [Fact]
    public void NetStepElements_ResetClearsGroup()
    {
        StepElementGroup group = CreateElementGroup();
        group.UpdateStep(5);
        group.Add(1);
        group.Remove(1);
        group.Reset();
        Assert.Equal(0, group.Count);
        Assert.Equal(0u, group.Step);
        Assert.False(group.HasDelta());
    }

    // ---------- 10. Детерминизм ----------

    [Fact]
    public void Determinism_ThousandStepsAreIdentical()
    {
        (uint hash, int packets, uint digest) first = RunDeterministic(0x51EED2026UL);
        (uint hash, int packets, uint digest) second = RunDeterministic(0x51EED2026UL);

        Assert.Equal(1000, first.packets);
        Assert.Equal(first.packets, second.packets);
        Assert.Equal(first.hash, second.hash);
        Assert.Equal(first.digest, second.digest);
        Assert.NotEqual(StateFormat.FnvOffsetBasis, first.hash);
    }

    [Fact]
    public void Determinism_DifferentSeedsProduceDifferentTraffic()
    {
        var first = RunDeterministic(1UL);
        var second = RunDeterministic(2UL);
        Assert.NotEqual(first.Hash, second.Hash);
    }

    // ---------- Вспомогательные методы ----------

    private static SyncStateSet CreateSyncState()
    {
        var state = new SyncStateSet();
        state.AddInt8("i8");
        state.AddInt16("i16");
        state.AddVarInt("vari");
        state.AddUInt8("u8");
        state.AddUInt16("u16");
        state.AddVarUInt("varu");
        state.AddSize("size");
        state.AddFloat32("f32");
        state.AddDouble("f64");
        state.AddNormalized8("n8");
        state.AddNormalized16("n16");
        state.AddFixed8("fix8");
        state.AddFixed16("fix16");
        state.AddVarFixed("varfix");
        state.AddVarFixed("varfix-slow", 1000.0);
        state.AddBool("flag");
        state.AddEvent("evt");
        state.AddString("name");
        state.AddBytes("blob");
        state.AddEnum<Mood>("mood");
        state.AddData("vec", new Vec3Serializer());
        return state;
    }

    private static SyncStateSet CreateVarState()
    {
        var state = new SyncStateSet();
        state.AddVarInt("vari");
        state.AddVarUInt("varu");
        state.AddVarFixed("varfix", 1024.0);
        return state;
    }

    private static SyncStateSet WithFilledValues()
    {
        SyncStateSet state = CreateSyncState();
        state.Field<Int8Field>("i8").Set(-12);
        state.Field<Int16Field>("i16").Set(-1234);
        state.Field<VarIntField>("vari").Set(-70_000);
        state.Field<UInt8Field>("u8").Set(200);
        state.Field<UInt16Field>("u16").Set(60_000);
        state.Field<VarUIntField>("varu").Set(300_000);
        state.Field<SizeField>("size").Set(999);
        state.Field<Float32Field>("f32").Set(1.25f);
        state.Field<DoubleField>("f64").Set(-2.5);
        state.Field<Normalized8Field>("n8").Set(0.25f);
        state.Field<Normalized16Field>("n16").Set(0.75f);
        state.Field<Fixed8Field>("fix8").Set(-1.5);
        state.Field<Fixed16Field>("fix16").Set(12.345);
        state.Field<VarFixedField>("varfix").Set(-0.125);
        state.Field<VarFixedField>("varfix-slow").Set(3.14159);
        state.Field<BoolField>("flag").Set(true);
        state.Field<EventField>("evt").Trigger(3);
        state.Field<StringField>("name").Set("Дарк Спейс");
        state.Field<BytesField>("blob").Set(new byte[] { 1, 2, 3, 250 });
        state.Field<EnumField<Mood>>("mood").Set(Mood.Cheerful);
        state.Field<DataField<Vec3>>("vec").Set(new Vec3(1.5f, -2.5f, 0.125f));
        return state;
    }

    private static StepStateSet CreateStepState()
    {
        var state = new StepStateSet();
        state.AddInt16("hp");
        state.AddFloat32("x");
        state.AddFloat32("y");
        state.AddBool("alive");
        return state;
    }

    private static StepElementGroup CreateElementGroup()
        => new(() =>
        {
            var state = new StepStateSet();
            state.AddUInt16("kind");
            state.AddFloat32("x");
            state.AddFloat32("y");
            return state;
        });

    private static void AssertSameValues(StateSet expected, StateSet actual)
    {
        Assert.Equal(expected.FieldCount, actual.FieldCount);
        for (int index = 0; index < expected.FieldCount; index++)
        {
            StateField left = expected.Fields[index];
            StateField right = actual.Fields[index];
            Assert.Equal(left.Name, right.Name);
            Assert.Equal(ReadValue(left), ReadValue(right));
        }
    }

    private static object ReadValue(StateField field) => field switch
    {
        Int8Field f => f.Value,
        Int16Field f => f.Value,
        VarIntField f => f.Value,
        UInt8Field f => f.Value,
        UInt16Field f => f.Value,
        VarUIntField f => f.Value,
        SizeField f => f.Value,
        Float32Field f => f.Value,
        DoubleField f => f.Value,
        Normalized8Field f => f.RawValue,
        Normalized16Field f => f.RawValue,
        Fixed8Field f => f.RawValue,
        Fixed16Field f => f.RawValue,
        VarFixedField f => f.RawValue,
        BoolField f => f.Value,
        EventField f => f.Occurrences,
        StringField f => f.Value,
        BytesField f => Convert.ToHexString(f.Value),
        EnumField<Mood> f => f.Value,
        DataField<Vec3> f => f.Value,
        _ => throw new InvalidOperationException($"Нет чтения значения для {field.GetType().Name}."),
    };

    /// <summary>Прогоняет 1000 шагов репликации и возвращает хеш трафика и итоговый digest схемы.</summary>
    private static (uint Hash, int Packets, uint Digest) RunDeterministic(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        SyncStateSet master = CreateSyncState();
        SyncStateSet slave = CreateSyncState();
        uint hash = StateFormat.FnvOffsetBasis;
        var packetSizes = new List<int>(1000);

        for (int step = 0; step < 1000; step++)
        {
            master.Field<Int16Field>("i16").Set(random.NextInt(-40_000, 40_000));
            master.Field<VarUIntField>("varu").Set((uint)random.NextLong(0, uint.MaxValue));
            master.Field<Fixed16Field>("fix16").Set(random.NextDouble(-1000.0, 1000.0));
            master.Field<Normalized8Field>("n8").Set(random.NextFloat());
            master.Field<VarFixedField>("varfix").Set(random.NextDouble(-0.5, 0.5));
            if (random.NextBool(0.05))
            {
                master.Field<EventField>("evt").Trigger();
            }

            if ((step % 25) == 0)
            {
                master.Field<StringField>("name").Set($"сектор-{step / 25}");
            }

            byte[] packet = master.WriteDeltaPacket();
            packetSizes.Add(packet.Length);
            hash = StateFormat.Fnv1a(hash, packet);

            slave.ReadDeltaPacket(packet);
            AssertSameValues(master, slave);
        }

        Assert.Equal(1000, packetSizes.Count);
        return (hash, packetSizes.Count, master.Digest);
    }
}
