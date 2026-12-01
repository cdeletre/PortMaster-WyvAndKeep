// Wyv and Keep PortMaster patcher (MIT License, see LICENSE.wkpatch.txt)
// Adds a "Full Screen (Stretch)" entry after "Full Screen (Desktop)" in the
// video options of the player's own WyvAndKeep.exe (Humble 2015-06-15 build or
// Steam Linux build, depot 263971 manifest 5481910378063456960).
// The choice is handled by the PortMaster class in the port's FNA.dll.
// The original is kept as WyvAndKeep.exe.orig and is what gets patched, so a
// newer wkpatch can be applied over an older one.
//
// usage: mono wkpatch.exe <WyvAndKeep.exe>

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class WkPatch
{
	static readonly string[] OriginalMd5 = {
		"7aa33fd93d4fbb4dc922d0f9ed90761e", // Humble Bundle
		"4142d111fa3fb45c5e407ec113e04f96", // Steam
	};
	const int FullscreenIndex = 4;

	static int Main(string[] args)
	{
		if (args.Length != 1)
		{
			Console.Error.WriteLine("usage: wkpatch.exe <WyvAndKeep.exe>");
			return 2;
		}
		string exe = args[0];
		string orig = exe + ".orig";
		string md5;
		using (var md5Alg = MD5.Create())
		using (var f = File.OpenRead(File.Exists(orig) ? orig : exe))
		{
			md5 = BitConverter.ToString(md5Alg.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
		}
		if (!OriginalMd5.Contains(md5))
		{
			Console.Error.WriteLine("wkpatch: unknown WyvAndKeep.exe (md5 " + md5 + "), not patching");
			return 1;
		}
		if (!File.Exists(orig))
		{
			File.Copy(exe, orig);
		}

		var module = ModuleDefinition.ReadModule(orig, new ReaderParameters { ReadingMode = ReadingMode.Immediate, InMemory = true });
		var fna = module.AssemblyReferences.Single(r => r.Name == "FNA");
		var pm = new TypeReference("Microsoft.Xna.Framework", "PortMaster", module, fna);
		var tInt = module.TypeSystem.Int32;
		var tBool = module.TypeSystem.Boolean;
		var tString = module.TypeSystem.String;

		var videoOptionChanged = new MethodReference("VideoOptionChanged", tBool, pm);
		videoOptionChanged.Parameters.Add(new ParameterDefinition(tInt));
		videoOptionChanged.Parameters.Add(new ParameterDefinition(tInt));
		var fullscreenVideoOption = new MethodReference("FullscreenVideoOption", tInt, pm);
		fullscreenVideoOption.Parameters.Add(new ParameterDefinition(tInt));
		var videoOptionLabel = new MethodReference("VideoOptionLabel", tString, pm);
		videoOptionLabel.Parameters.Add(new ParameterDefinition(tInt));
		videoOptionLabel.Parameters.Add(new ParameterDefinition(tInt));
		videoOptionLabel.Parameters.Add(new ParameterDefinition(tString));

		var menu = module.Types.Single(t => t.FullName == "Wyv_and_Keep.PauseMenu");
		var video = menu.Fields.Single(f => f.Name == "video");
		var actionRoot = menu.Methods.Single(m => m.Name == "ActionRoot").Body;
		var actionOptions = menu.Methods.Single(m => m.Name == "ActionOptions").Body;
		var drawOptions = menu.Methods.Single(m => m.Name == "DrawOptions").Body;

		// ActionOptions: video = Clamp(video, 0, 4) -> Clamp(video, 0, 5)
		var i = Find(actionOptions, x => IsLdsfld(x, video) && Is(x.Next, OpCodes.Ldc_I4_0)
			&& Is(x.Next.Next, OpCodes.Ldc_I4_4) && IsCall(x.Next.Next.Next, "Clamp"));
		i.Next.Next.OpCode = OpCodes.Ldc_I4_5;

		// ActionOptions: fullscreen = (video == 4) -> PortMaster.VideoOptionChanged(video, 4)
		i = Find(actionOptions, x => IsLdsfld(x, video) && Is(x.Next, OpCodes.Ldc_I4_4)
			&& Is(x.Next.Next, OpCodes.Ceq) && Is(x.Next.Next.Next, OpCodes.Dup));
		i.Next.Next.OpCode = OpCodes.Call;
		i.Next.Next.Operand = videoOptionChanged;

		// ActionRoot: if (fullscreen) video = 4 -> PortMaster.FullscreenVideoOption(4)
		i = Find(actionRoot, x => Is(x, OpCodes.Ldc_I4_4) && x.Next.OpCode == OpCodes.Stsfld
			&& x.Next.Operand is FieldReference && ((FieldReference) x.Next.Operand).Name == "video");
		actionRoot.GetILProcessor().InsertAfter(i, Instruction.Create(OpCodes.Call, fullscreenVideoOption));

		// DrawOptions: "Full Screen (Desktop)" -> PortMaster.VideoOptionLabel(video, 4, "Full Screen (Desktop)")
		i = Find(drawOptions, x => x.OpCode == OpCodes.Ldstr && (string) x.Operand == "Full Screen (Desktop)");
		i.OpCode = OpCodes.Ldsfld;
		i.Operand = video;
		var il = drawOptions.GetILProcessor();
		var a = Instruction.Create(OpCodes.Ldc_I4_4);
		var b = Instruction.Create(OpCodes.Ldstr, "Full Screen (Desktop)");
		var c = Instruction.Create(OpCodes.Call, videoOptionLabel);
		il.InsertAfter(i, a);
		il.InsertAfter(a, b);
		il.InsertAfter(b, c);

		// DrawOptions: right arrow shown while video < 4 -> video < 5 (bge in the Humble build, blt.s in the Steam build)
		i = Find(drawOptions, x => IsLdsfld(x, video) && Is(x.Next, OpCodes.Ldc_I4_4) && x.Next.Next != null
			&& (x.Next.Next.OpCode == OpCodes.Bge || x.Next.Next.OpCode == OpCodes.Bge_S
			|| x.Next.Next.OpCode == OpCodes.Blt || x.Next.Next.OpCode == OpCodes.Blt_S));
		i.Next.OpCode = OpCodes.Ldc_I4_5;

		string tmp = exe + ".tmp";
		module.Write(tmp);
		module.Dispose();
		File.Copy(tmp, exe, true);
		File.Delete(tmp);
		Console.WriteLine("wkpatch: WyvAndKeep.exe patched");
		return 0;
	}

	static Instruction Find(MethodBody body, Func<Instruction, bool> match)
	{
		var hits = body.Instructions.Where(x => x.Next != null && match(x)).ToList();
		if (hits.Count != 1)
		{
			throw new Exception("wkpatch: expected 1 match in " + body.Method.Name + ", found " + hits.Count);
		}
		return hits[0];
	}

	static bool Is(Instruction x, OpCode op)
	{
		return x != null && x.OpCode == op;
	}

	static bool IsLdsfld(Instruction x, FieldDefinition f)
	{
		return x.OpCode == OpCodes.Ldsfld && x.Operand is FieldReference && ((FieldReference) x.Operand).FullName == f.FullName;
	}

	static bool IsCall(Instruction x, string name)
	{
		return x != null && x.OpCode == OpCodes.Call && ((MethodReference) x.Operand).Name == name;
	}
}
