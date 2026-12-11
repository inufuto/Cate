namespace Inu.Cate.S2650;

// r0 is the only accumulator. r1 and r2 can hold variables. r3 is the stack pointer.
internal class ByteRegister(int id, string name) : Cate.ByteRegister(id, name)
{
    public static readonly ByteRegister R0 = new(1, "r0");
    public static readonly ByteRegister R1 = new(2, "r1");
    public static readonly ByteRegister R2 = new(3, "r2");
    public static readonly List<Cate.ByteRegister> Registers = [R0, R1, R2];
    public static readonly List<Cate.ByteRegister> IndexRegisters = [R1, R2];

    public bool IsAccumulator => Id == R0.Id;

    public override void LoadConstant(Instruction instruction, int value)
    {
        base.LoadConstant(instruction, value & 0xFF);
    }

    public override void LoadConstant(Instruction instruction, string value)
    {
        instruction.WriteLine($"\tlodi,{Name}\t{value}");
        Changed(instruction);
    }

    public override void LoadFromMemory(Instruction instruction, string label)
    {
        instruction.WriteLine($"\tloda,{Name}\t{label}");
        Changed(instruction);
    }

    public override void StoreToMemory(Instruction instruction, string label)
    {
        instruction.WriteLine($"\tstra,{Name}\t{label}");
    }

    private void Changed(Instruction instruction)
    {
        instruction.AddChanged(this);
        instruction.RemoveRegisterAssignment(this);
    }

    public override void CopyFrom(Instruction instruction, Cate.ByteRegister sourceRegister)
    {
        if (Equals(sourceRegister)) return;
        switch (sourceRegister) {
            case MemoryByte memoryByte:
                LoadFromMemory(instruction, memoryByte.Label);
                return;
            case ByteRegister source when IsAccumulator:
                instruction.WriteLine("\tlodz\t" + source.Name);
                break;
            case ByteRegister source when source.IsAccumulator:
                instruction.WriteLine("\tstrz\t" + Name);
                break;
            case ByteRegister source:
                using (instruction.ReserveRegister(R0)) {
                    R0.CopyFrom(instruction, source);
                    CopyFrom(instruction, R0);
                }
                return;
            default:
                throw new NotImplementedException();
        }
        Changed(instruction);
    }

    public override void LoadIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        Indirect(instruction, true, pointerRegister.Name, offset);
    }

    public override void StoreIndirect(Instruction instruction, Cate.WordRegister pointerRegister, int offset)
    {
        Indirect(instruction, false, pointerRegister.Name, offset);
    }

    public override void LoadIndirect(Instruction instruction, Variable pointer, int offset)
    {
        if (!IsMemoryPointer(instruction, pointer, offset)) {
            base.LoadIndirect(instruction, pointer, offset);
            return;
        }
        Indirect(instruction, true, pointer.MemoryAddress(0), offset);
    }

    public override void StoreIndirect(Instruction instruction, Variable pointer, int offset)
    {
        if (!IsMemoryPointer(instruction, pointer, offset)) {
            base.StoreIndirect(instruction, pointer, offset);
            return;
        }
        Indirect(instruction, false, pointer.MemoryAddress(0), offset);
    }

    public static bool IsMemoryPointer(Instruction instruction, Variable pointer, int offset)
    {
        if (offset is < 0 or > 255) return false;
        return pointer.Register == null &&
               instruction.GetVariableRegister(pointer, 0, r => r is Cate.WordRegister) == null;
    }

    private static void UsePointer(string pointer)
    {
        if (pointer.StartsWith("@W")) {
            Compiler.Instance.AddExternalName(pointer);
        }
    }

    private void Indirect(Instruction instruction, bool load, string pointer, int offset)
    {
        UsePointer(pointer);
        var mnemonic = load ? "loda" : "stra";
        if (offset == 0) {
            instruction.WriteLine($"\t{mnemonic},{Name}\t*{pointer}");
            if (load) {
                Changed(instruction);
            }
            return;
        }
        if (offset is < 0 or > 255) {
            IndirectFarOffset(instruction, load, pointer, offset);
            return;
        }
        if (IsAccumulator) {
            using var reservation = ByteOperation.ReserveAnyRegister(instruction, IndexRegisters);
            reservation.ByteRegister.LoadConstant(instruction, offset);
            instruction.WriteLine($"\t{mnemonic},{Name}\t*{pointer},{reservation.ByteRegister.Name}");
            if (load) {
                Changed(instruction);
            }
            return;
        }
        using var accumulator = instruction.ReserveRegister(R0);
        if (load) {
            LoadConstant(instruction, offset);
            instruction.WriteLine($"\tloda,r0\t*{pointer},{Name}");
            instruction.AddChanged(R0);
            CopyFrom(instruction, R0);
            return;
        }
        using var index = ByteOperation.ReserveAnyRegister(instruction, IndexRegisters.Where(r => !Equals(r)).ToList());
        R0.CopyFrom(instruction, this);
        index.ByteRegister.LoadConstant(instruction, offset);
        instruction.WriteLine($"\tstra,r0\t*{pointer},{index.ByteRegister.Name}");
    }

    // Indexed addressing (fixed address + index register) transfers data only through r0; the index register is r1, r2 or r3.
    public override void LoadIndexed(Instruction instruction, IndexedOperand operand)
    {
        if (!IsAccumulator) {
            using var accumulator = instruction.ReserveRegister(R0);
            R0.LoadIndexed(instruction, operand);
            CopyFrom(instruction, R0);
            return;
        }
        Indexed(instruction, "loda", operand);
        Changed(instruction);
    }

    public override void StoreIndexed(Instruction instruction, IndexedOperand operand)
    {
        if (!IsAccumulator) {
            using var accumulator = instruction.ReserveRegister(R0);
            R0.CopyFrom(instruction, this);
            R0.StoreIndexed(instruction, operand);
            return;
        }
        Indexed(instruction, "stra", operand);
    }

    private void Indexed(Instruction instruction, string mnemonic, IndexedOperand operand)
    {
        WithIndexRegister(instruction, operand,
            index => instruction.WriteLine($"\t{mnemonic},{Name}\t{operand.MemoryAddress()},{index.Name}"));
    }

    private static void WithIndexRegister(Instruction instruction, IndexedOperand operand, Action<Cate.ByteRegister> action)
    {
        var variable = operand.IndexVariable;
        if (instruction.GetVariableRegister(variable, 0, r => r is ByteRegister { IsAccumulator: false }) is Cate.ByteRegister register) {
            action(register);
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, IndexRegisters);
        reservation.ByteRegister.LoadFromMemory(instruction, variable, 0);
        action(reservation.ByteRegister);
    }

    private void OperateIndexed(Instruction instruction, string operation, bool change, IndexedOperand operand)
    {
        if (!IsAccumulator) {
            ViaAccumulator(instruction, change, r => r.Operate(instruction, operation, change, operand));
            return;
        }
        WithIndexRegister(instruction, operand,
            index => Emit(instruction, operation, change, $"\t{Mnemonic(operation)}a,{Name}\t{operand.MemoryAddress()},{index.Name}"));
    }

    private void IndirectFarOffset(Instruction instruction, bool load, string pointer, int offset)
    {
        var candidates = WordOperation.Registers.Where(r => r.Name != pointer).ToList();
        using var reservation = WordOperation.ReserveAnyRegister(instruction, candidates);
        var temporary = reservation.WordRegister;
        LoadPointer(instruction, temporary, pointer, offset);
        Indirect(instruction, load, temporary.Name, 0);
    }

    public override void Operate(Instruction instruction, string operation, bool change, int count)
    {
        switch (operation) {
            case "rrl":
            case "rrr":
                PslFlag.WithCarry.Reset(instruction);
                Instruction.Repeat(() => instruction.WriteLine($"\t{operation},{Name}"), count);
                if (change) {
                    Changed(instruction);
                }
                return;
            default:
                throw new NotImplementedException();
        }
    }

    public override void Operate(Instruction instruction, string operation, bool change, string operand)
    {
        Emit(instruction, operation, change, $"\t{Mnemonic(operation)}i,{Name}\t{operand}");
    }

    public override void Operate(Instruction instruction, string operation, bool change, Operand operand)
    {
        switch (operand) {
            case IntegerOperand integerOperand:
                Operate(instruction, operation, change, (integerOperand.IntegerValue & 0xFF).ToString());
                return;
            case StringOperand stringOperand:
                Operate(instruction, operation, change, stringOperand.StringValue);
                return;
            case VariableOperand variableOperand:
                var register = instruction.GetVariableRegister(variableOperand);
                if (register is Cate.ByteRegister byteRegister) {
                    OperateRegister(instruction, operation, change, byteRegister);
                    return;
                }
                OperateMemory(instruction, operation, change, variableOperand.MemoryAddress());
                return;
            case ByteRegisterOperand byteRegisterOperand:
                OperateRegister(instruction, operation, change, byteRegisterOperand.Register);
                return;
            case IndirectOperand indirectOperand:
                OperateIndirect(instruction, operation, change, indirectOperand);
                return;
            case IndexedOperand indexedOperand:
                OperateIndexed(instruction, operation, change, indexedOperand);
                return;
        }
        throw new NotImplementedException();
    }

    private void OperateRegister(Instruction instruction, string operation, bool change, Cate.ByteRegister source)
    {
        switch (source) {
            case MemoryByte memoryByte:
                OperateMemory(instruction, operation, change, memoryByte.Label);
                return;
            case ByteRegister register when Equals(register):
                OperateSelf(instruction, operation, change);
                return;
            case ByteRegister register when IsAccumulator:
                Emit(instruction, operation, change, $"\t{Mnemonic(operation)}z\t{register.Name}");
                return;
            case ByteRegister register:
                if (register.IsAccumulator) {
                    throw new NotImplementedException("Operation with r0 as the source on r1 or r2 is not supported.");
                }
                ViaAccumulator(instruction, change, r => r.OperateRegister(instruction, operation, change, register));
                return;
        }
        throw new NotImplementedException();
    }

    private void OperateSelf(Instruction instruction, string operation, bool change)
    {
        if (!IsAccumulator) {
            throw new NotImplementedException("Operation of r1 or r2 with itself is not supported.");
        }
        switch (operation) {
            case "and":
            case "ior":
                return;
            case "eor":
            case "sub":
                LoadConstant(instruction, 0);
                return;
            default:
                Emit(instruction, operation, change, $"\t{Mnemonic(operation)}z\t{Name}");
                return;
        }
    }

    private void OperateMemory(Instruction instruction, string operation, bool change, string label)
    {
        Emit(instruction, operation, change, $"\t{Mnemonic(operation)}a,{Name}\t{label}");
    }

    private void OperateIndirect(Instruction instruction, string operation, bool change, IndirectOperand indirectOperand)
    {
        if (!IsAccumulator) {
            ViaAccumulator(instruction, change, r => r.Operate(instruction, operation, change, indirectOperand));
            return;
        }
        var pointer = indirectOperand.Variable;
        var offset = indirectOperand.Offset;
        var register = pointer.Register ?? instruction.GetVariableRegister(pointer, 0);
        string pointerName;
        if (register is Cate.WordRegister wordRegister && offset is >= 0 and <= 255) {
            pointerName = wordRegister.Name;
        }
        else if (IsMemoryPointer(instruction, pointer, offset)) {
            pointerName = pointer.MemoryAddress(0);
        }
        else {
            using var reservation = WordOperation.ReserveAnyRegister(instruction, WordOperation.Registers);
            var temporary = reservation.WordRegister;
            if (register is Cate.WordRegister sourceRegister) {
                temporary.CopyFrom(instruction, sourceRegister);
            }
            else {
                temporary.LoadFromMemory(instruction, pointer, 0);
            }
            temporary.Add(instruction, offset);
            OperateThroughPointer(instruction, operation, change, temporary.Name, 0);
            return;
        }
        OperateThroughPointer(instruction, operation, change, pointerName, offset);
    }

    private static void LoadPointer(Instruction instruction, Cate.WordRegister temporary, string pointer, int offset)
    {
        var source = WordRegister.Registers.Find(r => r.Name == pointer);
        if (source != null) {
            temporary.CopyFrom(instruction, source);
        }
        else {
            temporary.LoadFromMemory(instruction, pointer);
        }
        temporary.Add(instruction, offset);
    }

    private void OperateThroughPointer(Instruction instruction, string operation, bool change, string pointer, int offset)
    {
        UsePointer(pointer);
        var mnemonic = Mnemonic(operation);
        if (offset == 0) {
            Emit(instruction, operation, change, $"\t{mnemonic}a,{Name}\t*{pointer}");
            return;
        }
        using var reservation = ByteOperation.ReserveAnyRegister(instruction, IndexRegisters);
        reservation.ByteRegister.LoadConstant(instruction, offset);
        Emit(instruction, operation, change, $"\t{mnemonic}a,{Name}\t*{pointer},{reservation.ByteRegister.Name}");
    }

    private void ViaAccumulator(Instruction instruction, bool change, Action<ByteRegister> action)
    {
        using var reservation = instruction.ReserveRegister(R0);
        R0.CopyFrom(instruction, this);
        action(R0);
        if (change) {
            CopyFrom(instruction, R0);
        }
    }

    private void Emit(Instruction instruction, string operation, bool change, string line)
    {
        switch (operation) {
            case "add":
            case "sub":
                PslFlag.WithCarry.Reset(instruction);
                break;
            case "addc":
            case "subc":
                PslFlag.WithCarry.Set(instruction);
                break;
        }
        instruction.WriteLine(line);
        if (change) {
            Changed(instruction);
        }
    }

    private static string Mnemonic(string operation) => operation switch
    {
        "addc" => "add",
        "subc" => "sub",
        _ => operation
    };

    public override void Save(Instruction instruction)
    {
        if (IsAccumulator) {
            Stack.UseStack();
            instruction.WriteLine(Stack.Push);
            return;
        }
        Stack.Save(instruction, "\tlodz\t" + Name);
    }

    public override void Restore(Instruction instruction)
    {
        if (IsAccumulator) {
            Stack.UseStack();
            instruction.WriteLine(Stack.Pop);
            instruction.AddChanged(this);
            return;
        }
        Stack.Restore(instruction, "\tstrz\t" + Name);
    }

    public override void Save(StreamWriter writer, string? comment, Instruction? instruction, int tabCount)
    {
        Stack.SaveRegister(Stack.Writer(writer, comment, tabCount), this, Stack.MustKeepR0(instruction, true));
    }

    public override void Restore(StreamWriter writer, string? comment, Instruction? instruction, int tabCount)
    {
        Stack.RestoreRegister(Stack.Writer(writer, comment, tabCount), this, Stack.MustKeepR0(instruction, false));
    }
}
