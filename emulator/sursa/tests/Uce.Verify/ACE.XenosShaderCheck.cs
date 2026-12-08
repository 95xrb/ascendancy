using System.Buffers.Binary;
using System.Globalization;
using Uce;

internal static class XenosShaderCheck
{
    internal static void Run(string fixture)
    {
        var covered = new HashSet<XenosControlOpcode>();
        var cases = 0;
        foreach (var line in File.ReadLines(Path.Combine(fixture, "xenos-shader-reference.txt")))
        {
            if (line.StartsWith('#'))
                continue;
            var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var word = new XenosInstruction(Hex(tokens[0]), Hex(tokens[1]), Hex(tokens[2]));
            var expected = tokens.Skip(3).Select(v => long.Parse(v, CultureInfo.InvariantCulture));
            var actual = Fields(word, covered);
            if (!expected.SequenceEqual(actual))
                throw new InvalidOperationException($"Xenos microcode mismatch for {word}: " +
                    string.Join(' ', expected.Zip(actual).Select((p, i) => (p, i)).Where(x => x.p.First != x.p.Second).Take(3)));
            cases++;
        }
        if (cases != 2048 || covered.Count != 16)
            throw new InvalidOperationException("Unexpected Xenos shader test coverage.");

        // One control pair and a clause containing a serialized vertex fetch, followed by an ALU operation.
        uint[] body = [1u | (2u << 12) | (3u << 16), 0x2000, 0, 0, 0, 0, 0x1_0000, 0, 0];
        var bytes = new byte[body.Length * 4];
        for (var i = 0; i < body.Length; i++)
            BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4 * i), body[i]);
        var shader = new XenosShader(bytes);
        var clause = shader.Clause(shader.Controls[0]).ToArray();
        if (shader.Controls.Count != 2 || !shader.Controls[0].EndsOnExecution || clause.Length != 2 ||
            !clause[0].Fetch || !clause[0].Serialize || clause[0].Address != 1 ||
            clause[1].Fetch || clause[1].Instruction.Alu.VectorResultMask != 1)
            throw new InvalidOperationException("Xenos shader clause or byte order failed.");
        var truncated = new XenosShader(bytes.AsSpan(0, bytes.Length - 12));
        try
        {
            _ = truncated.Clause(truncated.Controls[0]).ToArray();
            throw new InvalidOperationException("Xenos accepted a truncated clause.");
        }
        catch (InvalidDataException) { }

        Console.WriteLine($"{cases} Xenos shader encodings / all 16 control opcodes compared with Xenia C++");
    }

    private static uint Hex(string value) => uint.Parse(value, NumberStyles.HexNumber);
    private static int B(bool value) => value ? 1 : 0;

    private static List<long> Fields(XenosInstruction word, HashSet<XenosControlOpcode> covered)
    {
        var values = new List<long>();
        var (first, second) = XenosInstruction.UnpackControl(word);
        foreach (var c in new[] { first, second })
        {
            covered.Add(c.Opcode);
            values.AddRange([c.Low, c.High, (int)c.Opcode, B(c.IsExec), B(c.EndsOnExecution)]);
            switch (c.Opcode)
            {
                case XenosControlOpcode.Exec or XenosControlOpcode.ExecEnd:
                    values.AddRange([c.Address, c.Count, c.Sequence, B(c.IsYield), B(c.PredicateClean)]);
                    break;
                case XenosControlOpcode.CondExecPred or XenosControlOpcode.CondExecPredEnd:
                    values.AddRange([c.Address, c.Count, c.Sequence, B(c.IsYield), B(c.PredicateClean), B(c.Condition)]);
                    break;
                case XenosControlOpcode.CondExec or XenosControlOpcode.CondExecEnd or
                    XenosControlOpcode.CondExecPredClean or XenosControlOpcode.CondExecPredCleanEnd:
                    values.AddRange([c.Address, c.Count, c.Sequence, B(c.IsYield), B(c.PredicateClean), c.BooleanConstant, B(c.Condition)]);
                    break;
                case XenosControlOpcode.LoopStart:
                    values.AddRange([c.Address, c.LoopConstant, B(c.ReusesLoopAddress)]);
                    break;
                case XenosControlOpcode.LoopEnd:
                    values.AddRange([c.Address, c.LoopConstant, B(c.HasPredicatedBreak), B(c.Condition)]);
                    break;
                case XenosControlOpcode.CondCall or XenosControlOpcode.CondJump:
                    values.AddRange([c.Address, B(c.IsUnconditional), B(c.IsPredicated), c.BooleanConstant, B(c.Condition)]);
                    break;
                case XenosControlOpcode.Alloc:
                    values.AddRange([c.AllocationType, c.AllocationSize]);
                    break;
                case XenosControlOpcode.Return:
                    values.Add(B(c.UsesAddressRegister));
                    break;
            }
        }
        var f = word.Fetch;
        values.AddRange([f.Opcode, f.Source, f.Destination, B(f.SourceRelative), B(f.DestinationRelative),
            f.DestinationSwizzle, B(f.IsPredicated), B(f.PredicateCondition)]);
        values.AddRange(f.IsVertex
            ? [f.Constant, f.SourceSwizzle, f.VertexPrefetchCountMinusOne, B(f.VertexMiniFetch), f.VertexFormat,
                f.VertexExponent, B(f.VertexSigned), B(f.VertexNormalized), f.VertexFractionMode, B(f.VertexIndexRounded),
                f.VertexStride, f.VertexOffset]
            : [f.Constant, f.SourceSwizzle, f.Dimension, B(f.FetchValidOnly), B(f.UnnormalizedCoordinates),
                f.MagnificationFilter, f.MinificationFilter, f.MipFilter, f.AnisotropicFilter,
                f.VolumeMagnificationFilter, f.VolumeMinificationFilter, B(f.ComputedLod), B(f.RegisterLod),
                B(f.RegisterGradients), f.SampleLocation, (int)(f.LodBias * 16),
                (int)(f.OffsetX * 2), (int)(f.OffsetY * 2), (int)(f.OffsetZ * 2)]);
        var a = word.Alu;
        values.AddRange([a.VectorOpcode, a.ScalarOpcode, a.VectorDestination, a.ScalarDestination,
            B(a.VectorDestinationRelative), B(a.ScalarDestinationRelative), B(a.IsPredicated), B(a.PredicateCondition),
            a.VectorMask, a.ScalarMask, B(a.VectorClamp), B(a.ScalarClamp), a.VectorResultMask, a.ScalarResultMask,
            a.ConstantZeroMask, a.ConstantOneMask, B(a.AbsoluteConstants), B(a.ConstantUsesLoopAddress), B(a.IsExport),
            a.ScalarConstantOperationRegister]);
        for (int i = 1; i <= 3; i++)
        {
            var src = a.Operand(i);
            values.AddRange([src.EncodedRegister, src.Swizzle, B(src.Negated), B(src.IsTemporary), B(src.ConstantAddressed)]);
        }
        return values;
    }
}
