	extrn @W0
cseg
; @W0 = @W0 >> r1 (logical)
cate.ShiftRightWord: public cate.ShiftRightWord
	ppsl H'0A'          ; COM=1 (unsigned compare), WC=1
	comi,r1 16
	bcfr,lt clear       ; count >= 16
	comi,r1 8
	bctr,lt bits
	loda,r0 @W0         ; count 8..15: move the high byte to the low byte
	stra,r0 @W0+1
	lodi,r0 0
	stra,r0 @W0
	andi,r1 7
bits:
	comi,r1 0
	retc eq
	do
		cpsl H'01'      ; C=0
		loda,r0 @W0
		rrr r0
		stra,r0 @W0
		loda,r0 @W0+1
		rrr r0
		stra,r0 @W0+1
	whiled r1
	retc un
clear:
	lodi,r0 0
	stra,r0 @W0
	stra,r0 @W0+1
	retc un
