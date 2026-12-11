using System.Diagnostics;

namespace Inu.Cate.S2650;

internal class Compiler() : Cate.Compiler(new ByteOperation(), new WordOperation())
{
    public new static Compiler Instance => (Compiler)Cate.Compiler.Instance;

    public override void AddSavingRegister(ISet<Register> registers, Register register)
    {
        // r0 is a scratch register of every instruction and carries the result, so it is never saved.
        if (register.Equals(ByteRegister.R0)) return;
        base.AddSavingRegister(registers, register);
    }

    public override void SaveRegisters(StreamWriter writer, ISet<Register> registers, Function instruction)
    {
        var ordered = SavingRegisters(registers).OrderBy(register => register).ToList();
        SaveRegisters(writer, ordered.Select(register => (register, (string?)null)), null, 0);
    }

    public override void SaveRegisters(StreamWriter writer, IEnumerable<Variable> variables, Instruction? instruction, int tabCount)
    {
        var registers = DistinctRegisters(variables).OrderBy(pair => pair.Key)
            .Select(pair => (pair.Key, (string?)("\t; " + string.Join(',', pair.Value.Select(variable => variable.Name)))));
        SaveRegisters(writer, registers, instruction, tabCount);
    }

    private static void SaveRegisters(StreamWriter writer, IEnumerable<(Register Register, string? Comment)> registers,
        Instruction? instruction, int tabCount)
    {
        var ordered = registers.ToList();
        if (ordered.Count == 0) return;
        Stack.PreserveR0(Stack.Writer(writer, null, tabCount), Stack.MustKeepR0(instruction, true), () => {
            foreach (var (register, comment) in ordered) {
                Stack.SaveRegister(Stack.Writer(writer, comment, tabCount), register, false);
            }
        });
    }

    public override void RestoreRegisters(StreamWriter writer, ISet<Register> registers, int byteCount)
    {
        var ordered = SavingRegisters(registers).OrderByDescending(register => register).ToList();
        RestoreRegisters(writer, ordered.Select(register => (register, (string?)null)), null, 0);
    }

    public override void RestoreRegisters(StreamWriter writer, IEnumerable<Variable> variables, Instruction? instruction, int tabCount)
    {
        var registers = DistinctRegisters(variables).OrderByDescending(pair => pair.Key)
            .Select(pair => (pair.Key, (string?)("\t; " + string.Join(',', pair.Value.Select(variable => variable.Name)))));
        RestoreRegisters(writer, registers, instruction, tabCount);
    }

    private static void RestoreRegisters(StreamWriter writer, IEnumerable<(Register Register, string? Comment)> registers,
        Instruction? instruction, int tabCount)
    {
        var ordered = registers.ToList();
        if (ordered.Count == 0) return;
        Stack.PreserveR0(Stack.Writer(writer, null, tabCount), Stack.MustKeepR0(instruction, false), () => {
            foreach (var (register, comment) in ordered) {
                Stack.RestoreRegister(Stack.Writer(writer, comment, tabCount), register, false);
            }
        });
    }

    public override void AllocateRegisters(List<Variable> variables, Function function)
    {
        var usageOrdered = variables.Where(v => v.Register == null && v is { Static: false, Parameter: not { Register: null } })
            .OrderByDescending(v => v.Usages.Count).ThenBy(v => v.Range).ToList();
        foreach (var variable in usageOrdered) {
            Register? register = variable.Type.ByteCount switch
            {
                1 => MostAdaptableRegister(variable, ByteRegister.IndexRegisters),
                2 => MostAdaptableRegister(variable, WordCandidates),
                _ => null
            };
            if (register == null) continue;
            variable.Register = register;
        }

        foreach (var variable in variables.Where(v => v.Register == null && !v.Static)) {
            var parameterRegister = variable.Parameter?.Register;
            switch (parameterRegister) {
                case ByteRegister byteRegister when !byteRegister.IsAccumulator && !Conflict(variable.Intersections, byteRegister) && CanAllocate(variable, byteRegister):
                case WordRegister when !Conflict(variable.Intersections, parameterRegister) && CanAllocate(variable, parameterRegister):
                    variable.Register = parameterRegister;
                    break;
            }
        }
    }

    private static readonly List<Cate.WordRegister> WordCandidates = [WordRegister.W2, WordRegister.W4, WordRegister.W6, WordRegister.W0];

    private static bool CanAllocate(Variable variable, Register register)
    {
        var function = variable.Block.Function;
        Debug.Assert(function != null);
        var first = variable.Usages.First().Key;
        var last = variable.Usages.Last().Key;
        for (var address = first; address <= last; ++address) {
            var instruction = function.Instructions[address];
            if (instruction.RegisterAdaptability(variable, register) == null) {
                return false;
            }
        }
        return true;
    }

    // Parameters are assigned to registers by their position: r0, r1, r2 for bytes and @W0, @W2, @W4, @W6 for words.
    public override Register? ParameterRegister(int index, ParameterizableType type)
    {
        switch (type.ByteCount) {
            case 1:
                return index switch
                {
                    0 => ByteRegister.R0,
                    1 => ByteRegister.R1,
                    2 => ByteRegister.R2,
                    _ => null
                };
            case 2:
                return index switch
                {
                    0 => WordRegister.W0,
                    1 => WordRegister.W2,
                    2 => WordRegister.W4,
                    3 => WordRegister.W6,
                    _ => null
                };
            default:
                return null;
        }
    }

    public override Register? ReturnRegister(ParameterizableType type)
    {
        return type.ByteCount switch
        {
            1 => ByteRegister.R0,
            2 => WordRegister.W0,
            _ => null
        };
    }

    public override BinomialInstruction CreateBinomialInstruction(Function function, int operatorId,
        AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
    {
        var isByte = destinationOperand.Type.ByteCount == 1;
        switch (operatorId) {
            case '|' or '^' or '&' or '+' or '-':
                return isByte
                    ? new ByteBinomialInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand)
                    : new WordBinomialInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand);
            case Keyword.ShiftLeft or Keyword.ShiftRight:
                return isByte
                    ? new ByteShiftInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand)
                    : new WordShiftInstruction(function, operatorId, destinationOperand, leftOperand, rightOperand);
            default:
                throw new NotImplementedException("Operator '" + Inu.Language.ReservedWord.FromId(operatorId) + "' is not supported by Cate26 (no multiply/divide runtime).");
        }
    }

    public override Cate.MonomialInstruction CreateMonomialInstruction(Function function, int operatorId,
        AssignableOperand destinationOperand, Operand sourceOperand)
    {
        return new MonomialInstruction(function, operatorId, destinationOperand, sourceOperand);
    }

    public override Cate.ResizeInstruction CreateResizeInstruction(Function function,
        AssignableOperand destinationOperand,
        IntegerType destinationType, Operand sourceOperand, IntegerType sourceType)
    {
        return new ResizeInstruction(function, destinationOperand, destinationType, sourceOperand, sourceType);
    }

    public override Cate.CompareInstruction CreateCompareInstruction(Function function, int operatorId,
        Operand leftOperand, Operand rightOperand, Anchor anchor)
    {
        return new CompareInstruction(function, operatorId, leftOperand, rightOperand, anchor);
    }

    public override Cate.JumpInstruction CreateJumpInstruction(Function function, Anchor anchor)
    {
        return new JumpInstruction(function, anchor);
    }

    public override Cate.SubroutineInstruction CreateSubroutineInstruction(Function function,
        Function targetFunction, AssignableOperand? destinationOperand, List<Operand> sourceOperands)
    {
        // Loading a parameter register through an index register would disturb the other parameter registers.
        var operands = sourceOperands.Select(operand => operand is IndexedOperand ? LoadToTemporary(function, operand) : operand).ToList();
        return new SubroutineInstruction(function, targetFunction, destinationOperand, operands);
    }

    private Operand LoadToTemporary(Function function, Operand operand)
    {
        var variable = function.CreateTemporaryVariable(operand.Type);
        function.Instructions.Add(CreateLoadInstruction(function, variable.ToAssignableOperand(), operand));
        return variable.ToOperand();
    }

    public override Cate.ReturnInstruction CreateReturnInstruction(Function function, Operand? sourceOperand, Anchor anchor)
    {
        return new ReturnInstruction(function, sourceOperand, anchor);
    }

    public override Cate.DecrementJumpInstruction CreateDecrementJumpInstruction(Function function,
        AssignableOperand operand, Anchor anchor)
    {
        return new DecrementJumpInstruction(function, operand, anchor);
    }

    public override Cate.MultiplyInstruction CreateMultiplyInstruction(Function function,
        AssignableOperand destinationOperand, Operand leftOperand, int rightValue)
    {
        return new MultiplyInstruction(function, destinationOperand, leftOperand, rightValue);
    }

    protected override LoadInstruction CreateWordLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    {
        return new WordLoadInstruction(function, destinationOperand, sourceOperand);
    }

    protected override LoadInstruction CreateByteLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    {
        return new ByteLoadInstruction(function, destinationOperand, sourceOperand);
    }

    public override bool SupportsIndexedOperand => true;

    public override void BuildAssignmentInstructions(Assignment assignment, Function function, AssignableOperand destinationOperand)
    {
        if (destinationOperand is IndexedOperand) {
            BuildAssignmentInstructionsSeparately(assignment, function, destinationOperand);
            return;
        }
        base.BuildAssignmentInstructions(assignment, function, destinationOperand);
    }

    public override void WriteBeginningOfFunction(StreamWriter writer, Function function)
    {
        Stack.CurrentFunction = function;
    }

    public override ReadOnlySpan<char> EndOfFunction => "\tretc,un";

    public override IEnumerable<Register> IncludedRegisters(Register register)
    {
        if (register is Cate.WordRegister { Low: not null, High: not null } wordRegister) {
            return [wordRegister, wordRegister.High, wordRegister.Low];
        }
        return [register];
    }

    public override bool IsAssignedRegisterPrior() => true;

    private static Type ByteType(Operand operand)
    {
        return new IntegerType(1, operand.Type is IntegerType { Signed: true });
    }

    // Big endian: the high byte comes first.
    public override Operand HighByteOperand(Operand operand)
    {
        var byteType = ByteType(operand);
        switch (operand) {
            case IntegerOperand integerOperand:
                return new IntegerOperand(byteType, (integerOperand.IntegerValue >> 8) & 0xFF);
            case PointerOperand pointerOperand:
                return new StringOperand(byteType, "high(" + pointerOperand.MemoryAddress() + ")");
            case VariableOperand variableOperand:
                return variableOperand.Register is WordRegister wordRegister
                    ? new ByteRegisterOperand(byteType, wordRegister.High!)
                    : new VariableOperand(variableOperand.Variable, byteType, variableOperand.Offset);
            case IndirectOperand indirectOperand:
                return new IndirectOperand(indirectOperand.Variable, byteType, indirectOperand.Offset);
            default:
                throw new NotImplementedException();
        }
    }

    public override Operand LowByteOperand(Operand operand)
    {
        var byteType = ByteType(operand);
        switch (operand) {
            case IntegerOperand integerOperand:
                return new IntegerOperand(byteType, integerOperand.IntegerValue & 0xFF);
            case PointerOperand pointerOperand:
                return new StringOperand(byteType, "low(" + pointerOperand.MemoryAddress() + ")");
            case VariableOperand variableOperand:
                return variableOperand.Register is WordRegister wordRegister
                    ? new ByteRegisterOperand(byteType, wordRegister.Low!)
                    : new VariableOperand(variableOperand.Variable, byteType, variableOperand.Offset + 1);
            case IndirectOperand indirectOperand:
                return new IndirectOperand(indirectOperand.Variable, byteType, indirectOperand.Offset + 1);
            default:
                throw new NotImplementedException();
        }
    }

    public override void CallExternal(Instruction instruction, string functionName)
    {
        instruction.WriteLine("\tbsta,un\t" + functionName);
        AddExternalName(functionName);
        AfterCall(instruction);
    }

    // Both compiled functions and runtime routines may change r0, r1 and the program status.
    public static void AfterCall(Instruction instruction)
    {
        PslFlag.Forget(instruction);
        instruction.AddChanged(ByteRegister.R0);
        instruction.AddChanged(ByteRegister.R1);
        instruction.RemoveRegisterAssignment(ByteRegister.R0);
        instruction.RemoveRegisterAssignment(ByteRegister.R1);
    }
}
