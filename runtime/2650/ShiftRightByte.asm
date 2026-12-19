cseg
; r0 = r0 >> r1 (logical)
cate.ShiftRightByte: public cate.ShiftRightByte
	ppsl H'02'          ; COM=1 (unsigned compare)
	comi,r1 8
	bcfr,lt zero        ; count >= 8
	comi,r1 0
	retc eq
	cpsl H'08'          ; WC=0 (8-bit rotate)
	do
		rrr r0
		andi,r0 H'7F'
	whiled r1
	retc un
zero:
	lodi,r0 0
	retc un
