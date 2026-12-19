namespace Inu.Cate.S2650;

// r3 is the stack pointer. It is an offset from @Stack and is incremented before each store (push)
// and decremented before each load (pop), so no instruction that disturbs the carry is needed.
internal static class Stack
{
    public const string Push = "\tstra,r0\t@Stack-1,r3,+";
    public const string Pop = "\tloda,r0\t@Stack,r3,-";
    private const string TemporaryStore = "\tstra,r0\t@TempR0";
    private const string TemporaryLoad = "\tloda,r0\t@TempR0";

    public static void UseStack()
    {
        Compiler.Instance.AddExternalName("@Stack");
    }

    // r0 is dead at most places, but it carries parameters at the beginning and the result at the end of a function.
    public static Function? CurrentFunction { get; set; }

    public static bool MustKeepR0(Instruction? instruction, bool saving)
    {
        if (instruction != null) {
            if (instruction is ReturnInstruction || instruction.Address < instruction.Function.Parameters.Count) {
                return true;
            }
            // Following instructions may rely on the value that r0 is known to hold.
            if (!saving) {
                return instruction.IsRegisterAssigned(ByteRegister.R0);
            }
            // A call destroys r0, so the known value matters only if an argument is loaded from it.
            return instruction.PreviousInstructions.Any(previous => previous.IsRegisterAssigned(ByteRegister.R0) &&
                (!instruction.IsCalling() ||
                 instruction.SourceOperands.Any(operand => previous.MayProvideOperand(ByteRegister.R0, operand))));
        }
        var function = CurrentFunction;
        if (function == null) {
            return true;
        }
        if (saving) {
            return function.Parameters.Any(parameter => ByteRegister.R0.Equals(parameter.Register));
        }
        return Compiler.Instance.ReturnRegister((ParameterizableType)function.Type) is ByteRegister;
    }

    public static Action<string> Writer(StreamWriter writer, string? comment, int tabCount)
    {
        var first = true;
        return line =>
        {
            Instruction.WriteTabs(writer, tabCount);
            writer.WriteLine(first ? line + comment : line);
            first = false;
        };
    }

    public static void PreserveR0(Action<string> write, bool keepR0, Action action)
    {
        if (keepR0) {
            Compiler.Instance.AddExternalName("@TempR0");
            write(TemporaryStore);
        }
        action();
        if (keepR0) {
            write(TemporaryLoad);
        }
    }

    public static void Save(Action<string> write, bool keepR0, params string[] loads)
    {
        UseStack();
        PreserveR0(write, keepR0, () => {
            foreach (var load in loads) {
                write(load);
                write(Push);
            }
        });
    }

    public static void Restore(Action<string> write, bool keepR0, params string[] stores)
    {
        UseStack();
        PreserveR0(write, keepR0, () => {
            foreach (var store in stores) {
                write(Pop);
                write(store);
            }
        });
    }

    public static void SaveRegister(Action<string> write, Register register, bool keepR0)
    {
        switch (register) {
            case ByteRegister byteRegister when byteRegister.IsAccumulator:
                UseStack();
                write(Push);
                break;
            case ByteRegister byteRegister:
                Save(write, keepR0, "\tlodz\t" + byteRegister.Name);
                break;
            case MemoryByte memoryByte:
                Save(write, keepR0, "\tloda,r0\t" + memoryByte.Label);
                break;
            case WordRegister wordRegister:
                Save(write, keepR0, "\tloda,r0\t" + wordRegister.HighByte.Label, "\tloda,r0\t" + wordRegister.LowByte.Label);
                break;
            default:
                throw new NotImplementedException();
        }
    }

    public static void RestoreRegister(Action<string> write, Register register, bool keepR0)
    {
        switch (register) {
            case ByteRegister byteRegister when byteRegister.IsAccumulator:
                UseStack();
                write(Pop);
                break;
            case ByteRegister byteRegister:
                Restore(write, keepR0, "\tstrz\t" + byteRegister.Name);
                break;
            case MemoryByte memoryByte:
                Restore(write, keepR0, "\tstra,r0\t" + memoryByte.Label);
                break;
            case WordRegister wordRegister:
                Restore(write, keepR0, "\tstra,r0\t" + wordRegister.LowByte.Label, "\tstra,r0\t" + wordRegister.HighByte.Label);
                break;
            default:
                throw new NotImplementedException();
        }
    }

    public static void Save(Instruction instruction, params string[] loads)
    {
        var keepR0 = instruction.IsRegisterReserved(ByteRegister.R0);
        Save(instruction.WriteLine, keepR0, loads);
        Changed(instruction, keepR0);
    }

    public static void Restore(Instruction instruction, params string[] stores)
    {
        var keepR0 = instruction.IsRegisterReserved(ByteRegister.R0);
        Restore(instruction.WriteLine, keepR0, stores);
        Changed(instruction, keepR0);
    }

    private static void Changed(Instruction instruction, bool keepR0)
    {
        if (keepR0) return;
        instruction.AddChanged(ByteRegister.R0);
        instruction.RemoveRegisterAssignment(ByteRegister.R0);
    }
}
