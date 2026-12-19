cseg
; r0 = r0 >> r1 (arithmetic)
cate.ShiftRightSignedByte: public cate.ShiftRightSignedByte
	ppsl H'02'          ; COM=1 (unsigned compare)
	comi,r1 8
	if ge
		lodi,r1 7       ; shifting by 7 already gives the sign fill
	endif
	comi,r1 0
	retc eq
	cpsl H'08'          ; WC=0 (8-bit rotate)
	iorz r0
	bctr,lt negative
	do
		rrr r0
		andi,r0 H'7F'
	whiled r1
	retc un
negative:
	do
		rrr r0
		iori,r0 H'80'
	whiled r1
	retc un
