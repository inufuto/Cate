name=cate26

all: $(name).lib

.asm.obj:
	asm26.exe $*.asm

objects = ZSeg.obj \
	ShiftLeftByte.obj ShiftRightByte.obj ShiftRightSignedByte.obj \
	ShiftLeftWord.obj ShiftRightWord.obj ShiftRightSignedWord.obj \
	CompareWord.obj CompareSignedWord.obj

$(name).lib: $(objects)
	lib8.exe $(name).lib $(objects)
