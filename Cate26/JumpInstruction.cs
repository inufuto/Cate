namespace Inu.Cate.S2650;

internal class JumpInstruction(Function function, Anchor anchor) : Cate.JumpInstruction(function, anchor)
{
    public override void BuildAssembly()
    {
        if (Anchor.Address != Address + 1) {
            WriteJumpLine("\tbctr,un\t" + Anchor);
        }
    }
}