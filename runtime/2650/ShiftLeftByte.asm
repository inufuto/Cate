cseg
; r0 = r0 << r1
cate.ShiftLeftByte: public cate.ShiftLeftByte
	ppsl H'02'          ; COM=1 (unsigned compare)
	comi,r1 8
	bcfr,lt zero        ; count >= 8
	comi,r1 0
	retc eq
	cpsl H'08'          ; WC=0
	do
		addz r0
	whiled r1
	retc un
zero:
	lodi,r0 0
	retc un
