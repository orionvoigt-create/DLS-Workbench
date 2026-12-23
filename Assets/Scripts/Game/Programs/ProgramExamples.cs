using System.Collections.Generic;

namespace DLS.Game
{
	// Programs that come with the game, explained (the EXAMPLES list of the MPU window)
	public static class ProgramExamples
	{
		public readonly struct Example
		{
			public readonly string Name;
			public readonly string Description;
			public readonly Mpu Mpu;
			public readonly string Language;
			public readonly string Source;

			public Example(string name, string description, Mpu mpu, string language, string source)
			{
				Name = name;
				Description = description;
				Mpu = mpu;
				Language = language;
				Source = source;
			}
		}

		public static readonly List<Example> All = new()
		{
			new Example("COUNTER", "Counts up on the display, one step per clock", Mpu.Mpu1, ProgramTarget.LanguageSimple,
				"; COUNTER: counts up on the display\n" +
				"n = 0\n" +
				"forever\n" +
				"  show n\n" +
				"  n = n + 1\n" +
				"end\n"),
			new Example("TIMES TABLE", "Shows INPUT times 1 to 10, then stops", Mpu.Mpu1, ProgramTarget.LanguageSimple,
				"; TIMES TABLE: set INPUT to a number; this shows it times 1, 2, 3 ... 10\n" +
				"n = input\n" +
				"total = 0\n" +
				"repeat 10 times\n" +
				"  total = total + n\n" +
				"  show total\n" +
				"end\n"),
			new Example("FIBONACCI", "Shows 1 1 2 3 5 8 ... up to 233 (E9)", Mpu.Mpu1, ProgramTarget.LanguageInstructions,
				"; FIBONACCI: shows 1 1 2 3 5 8 13 ... up to 233 (E9), the biggest that fits in 8 bits\n" +
				"; Each number is the two before it added up.\n" +
				"A = 0x10                ; the RAM that keeps the number before\n" +
				"B = 0x11                ; the RAM that keeps the number shown now\n" +
				"        LOAD R1, 1\n" +
				"        STORE R1, [A]\n" +
				"        STORE R1, [B]\n" +
				"loop:   LOAD R1, [B]\n" +
				"        STORE R1, [OUTPUT]  ; show it\n" +
				"        LOAD R2, 233\n" +
				"        JUMP IF SAME done   ; 233: the next one wouldn't fit\n" +
				"        LOAD R2, [A]\n" +
				"        ADD R1, R2          ; the next one: A + B\n" +
				"        STORE R1, [B]\n" +
				"        SUB R1, R2          ; take A away again, and that's the old B\n" +
				"        STORE R1, [A]\n" +
				"        JUMP loop\n" +
				"done:   JUMP done           ; stop here\n"),
			new Example("LOCK", "Shows 01 (open) when INPUT is the code 42, EE when it isn't", Mpu.Mpu1, ProgramTarget.LanguageSimple,
				"; LOCK: set INPUT to the code. The display shows 01 (open) for 42, and EE for anything else\n" +
				"forever\n" +
				"  code = input\n" +
				"  if code is 42\n" +
				"    show 1\n" +
				"  else\n" +
				"    show 0xEE\n" +
				"  end\n" +
				"end\n"),
			new Example("LIGHT SHOW", "A light moves along the display: 01 02 04 ... 80", Mpu.Mpu1, ProgramTarget.LanguageInstructions,
				"; LIGHT SHOW: one light moves along the display: 01 02 04 08 10 20 40 80, then again\n" +
				"; (Turn on PINOUT on the display, or put an LED on each bit, to see it move.)\n" +
				"start:  LOAD R1, 1\n" +
				"loop:   STORE R1, [OUTPUT]  ; show it\n" +
				"        LOAD R2, 0x80\n" +
				"        JUMP IF SAME start  ; the last light: start again\n" +
				"        STORE R1, [0x10]\n" +
				"        LOAD R2, [0x10]\n" +
				"        ADD R1, R2          ; twice as much: the light moves one place\n" +
				"        JUMP loop\n"),
			new Example("COUNTER 2", "Counts up on the DISPLAY, one step per clock", Mpu.Mpu2, ProgramTarget.LanguageInstructions,
				"; COUNTER: counts up on the DISPLAY, one step per clock\n" +
				"        LOAD R1, 0\n" +
				"loop:   STORE R1, [DISPLAY]\n" +
				"        ADD R1, 1\n" +
				"        JUMP loop\n"),
			new Example("TIMES TABLE 2", "Shows the SWITCHES times 1 to 10, then stops", Mpu.Mpu2, ProgramTarget.LanguageSimple,
				"; TIMES TABLE: set the SWITCHES to a number; this shows it times 1, 2, 3 ... 10\n" +
				"n = switches\n" +
				"total = 0\n" +
				"repeat 10 times\n" +
				"  total = total + n\n" +
				"  show total\n" +
				"end\n"),
			new Example("FIBONACCI 2", "Shows 1 1 2 3 5 8 ... up to 233 (E9), using the registers", Mpu.Mpu2, ProgramTarget.LanguageInstructions,
				"; FIBONACCI: shows 1 1 2 3 5 8 13 ... up to 233 (E9) on the DISPLAY\n" +
				"; MPU 2 has four registers, so nothing has to go in the RAM.\n" +
				"        LOAD R1, 1          ; R1: the number before\n" +
				"        LOAD R2, 1          ; R2: the number shown now\n" +
				"        LOAD R4, 233\n" +
				"loop:   STORE R2, [DISPLAY]\n" +
				"        COMPARE R2, R4\n" +
				"        JUMP IF SAME done   ; 233: the next one wouldn't fit\n" +
				"        MOVE R3, R2         ; keep it\n" +
				"        ADD R2, R1          ; the next one\n" +
				"        MOVE R1, R3         ; and the one before it\n" +
				"        JUMP loop\n" +
				"done:   JUMP done           ; stop here\n"),
			new Example("LOCK 2", "Type the code 42 on the NUMBER PAD: 01 is open, EE is wrong", Mpu.Mpu2, ProgramTarget.LanguageSimple,
				"; LOCK: type the code on the NUMBER PAD. The DISPLAY shows 01 (open) for 42, and EE for anything else\n" +
				"forever\n" +
				"  code = pad\n" +
				"  if code is 42\n" +
				"    show 1\n" +
				"    lights 255\n" +
				"  else\n" +
				"    show 0xEE\n" +
				"    lights 0\n" +
				"  end\n" +
				"end\n"),
			new Example("LIGHT SHOW 2", "A light runs along the LED BAR and back", Mpu.Mpu2, ProgramTarget.LanguageSimple,
				"; LIGHT SHOW: a light runs along the LED BAR and back\n" +
				"forever\n" +
				"  x = 1\n" +
				"  repeat 7 times\n" +
				"    lights x\n" +
				"    x = x shifted left by 1\n" +
				"  end\n" +
				"  repeat 7 times\n" +
				"    lights x\n" +
				"    x = x shifted right by 1\n" +
				"  end\n" +
				"end\n"),
			new Example("HELLO", "Writes HELLO on the SCREEN", Mpu.Mpu2, ProgramTarget.LanguageSimple,
				"; HELLO: writes HELLO on the screen of MPU Board 2\n" +
				"say \"HELLO\"\n"),
			new Example("DICE GAME", "Press INT to roll: the DISPLAY shows 1 to 6", Mpu.Mpu2, ProgramTarget.LanguageInstructions,
				"; DICE GAME: press INT to roll. The DISPLAY shows 1 to 6, and the LIGHTS show as many lights.\n" +
				"; INT makes MPU 2 call row F0 (while interrupts are on), and RETURN FROM INTERRUPT goes back.\n" +
				"        INTERRUPTS ON\n" +
				"wait:   JUMP wait           ; nothing to do but wait for INT\n" +
				"\n" +
				"        AT 0xF0             ; INT comes here\n" +
				"roll:   LOAD R1, [DICE]     ; 0 to 255\n" +
				"        LOAD R2, 7\n" +
				"        AND R1, R2          ; 0 to 7\n" +
				"        JUMP IF ZERO roll   ; 0: roll again\n" +
				"        COMPARE R1, R2\n" +
				"        JUMP IF SAME roll   ; 7: roll again\n" +
				"        STORE R1, [DISPLAY]\n" +
				"        LOAD R3, 0          ; lights: 1, 3, 7, 15 ... (one more each time)\n" +
				"        MOVE R4, R1\n" +
				"pips:   SHIFT LEFT R3, 1\n" +
				"        ADD R3, 1\n" +
				"        ADD R4, 255         ; one fewer\n" +
				"        JUMP IF NOT ZERO pips\n" +
				"        STORE R3, [LIGHTS]\n" +
				"        RETURN FROM INTERRUPT\n")
		};
	}
}
