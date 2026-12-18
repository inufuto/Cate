using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Inu.Cate.Mos6502;

internal class Compiler(bool parameterRegister) : Cate.Compiler(new ByteOperation(), new WordOperation())
{
    public const string ZeroPageLabel = "@zp";

    public new static Compiler Instance => (Compiler)Cate.Compiler.Instance;

    protected override void WriteAssembly(StreamWriter writer)
    {
        //writer.WriteLine("\tinclude\t'Cate6502.inc'");
        writer.WriteLine("extrn " + ZeroPageLabel);
        writer.WriteLine("extrn ZB0");
        base.WriteAssembly(writer);
    }

    public override void AddSavingRegister(ISet<Register> registers, Register register)
    {
        if (register is WordZeroPage wordZeroPage) {
            Debug.Assert(wordZeroPage.Low != null);
            Debug.Assert(wordZeroPage.High != null);
            base.AddSavingRegister(registers, wordZeroPage.Low);
            base.AddSavingRegister(registers, wordZeroPage.High);
        }
        if (register is WordZeroPage WordZeroPage) {
            Debug.Assert(WordZeroPage.Low != null);
            Debug.Assert(WordZeroPage.High != null);
            base.AddSavingRegister(registers, WordZeroPage.Low);
            base.AddSavingRegister(registers, WordZeroPage.High);
        }
        else {
            base.AddSavingRegister(registers, register);
        }
    }

    public override void SaveRegisters(StreamWriter writer, ISet<Register> registers, Function instruction)
    {
        base.SaveRegisters(writer, registers, instruction);
    }


    public override void AllocateRegisters(List<Variable> variables, Function function)
    {
        var shortRange = variables.Where(v => v.Register == null && v is { Static: false, Parameter: null, Range: <= 1, UsedAsIndex: false }).OrderBy(v => v.Usages.Count).ToList();
        foreach (var variable in shortRange.Where(variable => variable.Type.ByteCount == 1 && !Conflict(variable.Intersections, ByteRegister.A) && CanAllocate(variable, ByteRegister.A))) {
            variable.Register = ByteRegister.A;
        }
        var rangeOrdered = variables.Where(v => v.Register == null && v is { Static: false, Parameter: null }).OrderBy(v => v.Range)
            .ThenBy(v => v.Usages.Count);
        foreach (var variable in rangeOrdered.Where(v => v.Range <= 1)) {
            if (variable.Type.ByteCount != 1 || Conflict(variable.Intersections, ByteRegister.X) ||
                !CanAllocate(variable, ByteRegister.X))
                continue;
            variable.Register = ByteRegister.X;
        }

        var usageOrdered = variables.Where(v => v.Register == null && v is { Static: false, Parameter: not { Register: null } }).OrderByDescending(v => v.Usages.Count).ThenBy(v => v.Range).ToList();
        foreach (var variable in usageOrdered) {
            var variableType = variable.Type;
            Register? register;
            if (variableType.ByteCount == 1) {
                register = MostAdaptableRegister(variable, ByteZeroPage.Registers);
            }
            else {
                register = MostAdaptableRegister(variable, WordZeroPage.Registers);
            }
            if (register == null) continue;
            variable.Register = register;
        }

        foreach (var variable in variables.Where(v => v.Register == null && !v.Static)) {
            if (variable.Parameter?.Register == null) continue;
            var register = variable.Parameter.Register;
            if (register is not (ByteZeroPage or WordZeroPage or WordZeroPage)) continue;
            if (register is ByteRegister byteRegister && !Conflict(variable.Intersections, byteRegister)) {
                variable.Register = byteRegister;
            }
            else if (register is ByteRegister) {
                register = MostAdaptableRegister(variable, ByteZeroPage.Registers);
                if (register != null) {
                    variable.Register = register;
                }
            }
            else if (register is WordRegister wordRegister) {
                if ((variable.Type is PointerType { ElementType: StructureType _ }) || Conflict(variable.Intersections, wordRegister)) {
                    var candidates = WordZeroPage.Registers;
                    register = MostAdaptableRegister(variable, candidates);
                    if (register != null) {
                        variable.Register = register;
                    }
                }
                else {
                    variable.Register = wordRegister;
                    break;
                }
            }
        }
    }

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

    public override Register? ParameterRegister(int index, ParameterizableType type)
    {
        if (!parameterRegister) return null;
        if (index == 0) {
            return type.ByteCount switch
            {
                1 => ByteRegister.Y,
                2 => PairWordRegister.Xy,
                _ => null
            };
        }
        return null;
    }

    public override Register? ReturnRegister(ParameterizableType type)
    {
        return type.ByteCount switch
        {
            1 => ByteRegister.Y,
            2 => PairWordRegister.Xy,
            _ => null
        };
    }

    protected override LoadInstruction CreateByteLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    {
        return new ByteLoadInstruction(function, destinationOperand, sourceOperand);
    }

    protected override LoadInstruction CreateWordLoadInstruction(Function function, AssignableOperand destinationOperand, Operand sourceOperand)
    {
        return new WordLoadInstruction(function, destinationOperand, sourceOperand);
    }

    public override BinomialInstruction CreateBinomialInstruction(Function function, int operatorId,
        AssignableOperand destinationOperand, Operand leftOperand, Operand rightOperand)
    {
        if (destinationOperand.Type.ByteCount == 1) {
            return operatorId switch
            {
                '|' or '^' or '&' => new ByteBitInstruction(function, operatorId, destinationOperand, leftOperand,
                    rightOperand),
                '+' or '-' => new ByteAddOrSubtractInstruction(function, operatorId, destinationOperand,
                    leftOperand, rightOperand),
                Keyword.ShiftLeft or Keyword.ShiftRight => new ByteShiftInstruction(function, operatorId,
                    destinationOperand, leftOperand, rightOperand),
                _ => throw new NotImplementedException()
            };
        }
        return operatorId switch
        {
            '|' or '^' or '&' => new WordBinomialInstruction(function, operatorId, destinationOperand, leftOperand,
                rightOperand),
            '+' or '-' => new WordBinomialInstruction(function, operatorId, destinationOperand, leftOperand,
                rightOperand),
            Keyword.ShiftLeft or Keyword.ShiftRight => new WordShiftInstruction(function, operatorId,
                destinationOperand, leftOperand, rightOperand),
            _ => throw new NotImplementedException()
        };
    }

    public override Cate.MonomialInstruction CreateMonomialInstruction(Function function, int operatorId,
        AssignableOperand destinationOperand,
        Operand sourceOperand)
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
        Operand leftOperand, Operand rightOperand,
        Anchor anchor)
    {
        return new CompareInstruction(function, operatorId, leftOperand, rightOperand, anchor);
    }

    public override Cate.JumpInstruction CreateJumpInstruction(Function function, Anchor anchor)
    {
        return new JumpInstruction(function, anchor);
    }

    public override Cate.SubroutineInstruction CreateSubroutineInstruction(Function function,
        Function targetFunction,
        AssignableOperand? destinationOperand,
        List<Operand> sourceOperands)
    {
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

    public override ReadOnlySpan<char> EndOfFunction => "\trts";

    public override Cate.MultiplyInstruction CreateMultiplyInstruction(Function function,
        AssignableOperand destinationOperand, Operand leftOperand,
        int rightValue)
    {
        return new MultiplyInstruction(function, destinationOperand, leftOperand, rightValue);
    }

    public override IEnumerable<Register> IncludedRegisters(Register register)
    {
        return new List<Register>() { register };
    }

    public override bool IsAssignedRegisterPrior() => true;

    public override bool SupportsIndexedOperand => true;

    public override void BuildAssignmentInstructions(Assignment assignment, Function function, AssignableOperand destinationOperand)
    {
        if (destinationOperand is IndexedOperand) {
            BuildAssignmentInstructionsSeparately(assignment, function, destinationOperand);
            return;
        }
        base.BuildAssignmentInstructions(assignment, function, destinationOperand);
    }


    public override Operand HighByteOperand(Operand operand)
    {
        var newType = ToByteType(operand);
        switch (operand) {
            case IntegerOperand integerOperand:
                return new StringOperand(newType, "high " + integerOperand.IntegerValue);
            case PointerOperand pointerOperand:
                return new StringOperand(newType, "high(" + pointerOperand.MemoryAddress() + ")");
            case VariableOperand variableOperand:
                switch (variableOperand.Register) {
                    case WordRegister wordRegister:
                        Debug.Assert(wordRegister.High != null);
                        return new ByteRegisterOperand(newType, wordRegister.High);
                    default:
                        return new VariableOperand(variableOperand.Variable, newType, variableOperand.Offset + 1);
                }
            case IndirectOperand indirectOperand:
                return new IndirectOperand(indirectOperand.Variable, newType, indirectOperand.Offset + 1);
            default:
                throw new NotImplementedException();
        }
    }

    public override Operand LowByteOperand(Operand operand)
    {
        var newType = ToByteType(operand);
        switch (operand) {
            case IntegerOperand integerOperand:
                return new StringOperand(newType, "low " + integerOperand.IntegerValue);
            case PointerOperand pointerOperand:
                return new StringOperand(newType, "low(" + pointerOperand.MemoryAddress() + ")");
            case VariableOperand variableOperand:
                switch (variableOperand.Register) {
                    case WordRegister wordRegister:
                        Debug.Assert(wordRegister.Low != null);
                        return new ByteRegisterOperand(newType, wordRegister.Low);
                    default:
                        return new VariableOperand(variableOperand.Variable, newType, variableOperand.Offset);
                }
            case IndirectOperand indirectOperand:
                return new IndirectOperand(indirectOperand.Variable, newType, indirectOperand.Offset);
        }
        throw new NotImplementedException();
    }

    public override void CallExternal(Instruction instruction, string externalName)
    {
        instruction.WriteLine("\tjsr\t" + externalName);
        Instance.AddExternalName(externalName);
    }

    public virtual void LoadIndirect(Instruction instruction, ByteRegister byteRegister, WordZeroPage zeroPage, int offset)
    {
        Debug.Assert(!Equals(byteRegister, ByteRegister.Y));
        ByteRegister.Y.LoadConstant(instruction, offset);
        instruction.WriteLine("\tld" + byteRegister.AsmName + "\t(" + zeroPage.Name + "),y");
    }

    public virtual void StoreIndirect(Instruction instruction, ByteRegister byteRegister, WordZeroPage zeroPage, int offset)
    {
        Debug.Assert(!Equals(byteRegister, ByteRegister.Y));
        ByteRegister.Y.LoadConstant(instruction, offset);
        instruction.WriteLine("\tst" + byteRegister.AsmName + "\t(" + zeroPage.AsmName + "),y");
    }

    public virtual void OperateIndirect(Instruction instruction, string operation, WordZeroPage zeroPage, int offset, int count)
    {
        ByteRegister.Y.LoadConstant(instruction, offset);
        for (var i = 0; i < count; ++i) {
            instruction.WriteLine("\t" + operation + "\t(" + zeroPage.Name + "),y");
        }
    }

    public virtual void ClearByte(Instruction instruction, VariableOperand variableOperand)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction);
        var register = reservation.ByteRegister;
        register.LoadConstant(instruction, 0);
        register.StoreToMemory(instruction, variableOperand.MemoryAddress());
        instruction.SetVariableRegister(variableOperand, register);
    }

    public virtual void ClearByte(Instruction instruction, string label)
    {
        using var reservation = ByteOperation.ReserveAnyRegister(instruction);
        var register = reservation.ByteRegister;
        register.LoadConstant(instruction, 0);
        register.StoreToMemory(instruction, label);
    }
}