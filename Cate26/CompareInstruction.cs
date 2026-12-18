namespace Inu.Cate.S2650;

internal class CompareInstruction(Function function, int operatorId, Operand leftOperand, Operand rightOperand, Anchor anchor)
    : Cate.CompareInstruction(function, operatorId, leftOperand, rightOperand, anchor)
{
    private bool IsOrdering => OperatorId is not (Keyword.Equal or Keyword.NotEqual);

    // Loading an index register or restoring a register destroys the condition code between the comparison and the branch,
    // so r1 and r2 cannot hold variables across an indirect access that needs an index.
    // Runtime word comparison needs @W0 for the left operand and @W2 for the right operand.
    public override int? RegisterAdaptability(Variable variable, Register register)
    {
        if (register is Cate.ByteRegister && (NeedsIndex(LeftOperand) || NeedsIndex(RightOperand))) {
            return null;
        }
        // The index register is loaded for an indexed operand and the restoring afterwards would destroy the condition code.
        if (register is Cate.ByteRegister && (LeftOperand is IndexedOperand || RightOperand is IndexedOperand) && !IsIndexVariable(variable)) {
            return null;
        }
        if (LeftOperand.Type.ByteCount != 1 && IsOrdering && register is Cate.WordRegister) {
            if (register.Equals(WordRegister.W0)) {
                return LeftOperand is VariableOperand left && left.Variable == variable && !IsRight(variable) ? 1 : null;
            }
            if (register.Equals(WordRegister.W2)) {
                return RightOperand is VariableOperand right && right.Variable == variable && !IsLeft(variable) ? 1 : null;
            }
        }
        return base.RegisterAdaptability(variable, register);
    }

    private bool IsLeft(Variable variable) => LeftOperand is VariableOperand operand && operand.Variable == variable;

    private bool IsRight(Variable variable) => RightOperand is VariableOperand operand && operand.Variable == variable;

    private bool IsIndexVariable(Variable variable) =>
        LeftOperand is IndexedOperand { IndexVariable: var left } && left == variable ||
        RightOperand is IndexedOperand { IndexVariable: var right } && right == variable;

    private static bool NeedsIndex(Operand operand) => operand is IndirectOperand { Offset: not 0 } || operand is IndirectOperand { Type.ByteCount: > 1 };

    protected override void CompareByte()
    {
        if (IsOrdering) {
            if (Signed) {
                PslFlag.Compare.Reset(this);
            }
            else {
                PslFlag.Compare.Set(this);
            }
        }
        var register = LeftOperand is VariableOperand variableOperand ? GetVariableRegister(variableOperand) as ByteRegister : null;
        if (register is { IsAccumulator: false } && IsDirectOperand(RightOperand)) {
            register.Operate(this, "com", false, RightOperand);
        }
        else {
            using var reservation = ReserveRegister(ByteRegister.R0);
            ByteRegister.R0.Load(this, LeftOperand);
            ByteRegister.R0.Operate(this, "com", false, RightOperand);
        }
        Branch(OperatorId, Anchor.ToString(), WriteJumpLine);
    }

    private bool IsDirectOperand(Operand operand)
    {
        return operand switch
        {
            IntegerOperand or StringOperand => true,
            VariableOperand variableOperand => GetVariableRegister(variableOperand) == null,
            _ => false
        };
    }

    private static void Branch(int operatorId, string label, Action<string> write)
    {
        var line = operatorId switch
        {
            Keyword.Equal => "\tbctr,eq\t",
            Keyword.NotEqual => "\tbcfr,eq\t",
            '<' => "\tbctr,lt\t",
            '>' => "\tbctr,gt\t",
            Keyword.LessEqual => "\tbcfr,gt\t",
            Keyword.GreaterEqual => "\tbcfr,lt\t",
            _ => throw new NotImplementedException()
        };
        write(line + label);
    }

    protected override void CompareWord()
    {
        if (IsOrdering) {
            CompareWordViaRuntime();
            return;
        }
        using var reservation = ReserveRegister(ByteRegister.R0);
        var r0 = ByteRegister.R0;
        var equal = OperatorId == Keyword.Equal;
        if (RightOperand is IntegerOperand { IntegerValue: 0 }) {
            r0.Load(this, Compiler.LowByteOperand(LeftOperand));
            r0.Operate(this, "ior", false, Compiler.HighByteOperand(LeftOperand));
            Branch(OperatorId, Anchor.ToString(), WriteJumpLine);
            return;
        }
        r0.Load(this, Compiler.HighByteOperand(LeftOperand));
        r0.Operate(this, "com", false, Compiler.HighByteOperand(RightOperand));
        if (equal) {
            var skip = Anchor.NewEndLabel();
            WriteLine("\tbcfr,eq\t" + skip);
            r0.Load(this, Compiler.LowByteOperand(LeftOperand));
            r0.Operate(this, "com", false, Compiler.LowByteOperand(RightOperand));
            WriteJumpLine("\tbctr,eq\t" + Anchor);
            WriteJumpLine(skip + ":");
        }
        else {
            WriteLine("\tbcfr,eq\t" + Anchor);
            r0.Load(this, Compiler.LowByteOperand(LeftOperand));
            r0.Operate(this, "com", false, Compiler.LowByteOperand(RightOperand));
            WriteJumpLine("\tbcfr,eq\t" + Anchor);
        }
    }

    private void CompareWordViaRuntime()
    {
        // The reservations must not save and restore the registers: restoring would destroy the condition code.
        using var leftReservation = WordOperation.ReserveRegister(this, WordRegister.W0, LeftOperand);
        using var rightReservation = WordOperation.ReserveRegister(this, WordRegister.W2, RightOperand);
        WordRegister.W0.Load(this, LeftOperand);
        WordRegister.W2.Load(this, RightOperand);
        WriteLine("\tbsta,un\t" + (Signed ? "cate.CompareSignedWord" : "cate.CompareWord"));
        Compiler.AddExternalName(Signed ? "cate.CompareSignedWord" : "cate.CompareWord");
        PslFlag.Forget(this);
        AddChanged(ByteRegister.R0);
        RemoveRegisterAssignment(ByteRegister.R0);
        Branch(OperatorId, Anchor.ToString(), WriteJumpLine);
    }
}
