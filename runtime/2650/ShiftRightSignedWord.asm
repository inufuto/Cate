	extrn @W0
cseg
; @W0 = @W0 >> r1 (arithmetic)
cate.ShiftRightSignedWord: public cate.ShiftRightSignedWord
	ppsl H'0A'          ; COM=1 (unsigned compare), WC=1
	comi,r1 16
	if ge
		lodi,r1 15      ; shifting by 15 already gives the sign fill
	endif
	comi,r1 8
	bctr,lt bits
	loda,r0 @W0         ; count 8..15: move the high byte to the low byte
	stra,r0 @W0+1
	iorz r0
	if lt
		lodi,r0 H'FF'
	else
		lodi,r0 0
	endif
	stra,r0 @W0
	andi,r1 7
bits:
	comi,r1 0
	retc eq
	loda,r0 @W0
	bctr,lt negative
	do
		cpsl H'01'      ; shift in 0
		loda,r0 @W0
		rrr r0
		stra,r0 @W0
		loda,r0 @W0+1
		rrr r0
		stra,r0 @W0+1
	whiled r1
	retc un
negative:
	do
		ppsl H'01'      ; shift in 1
		loda,r0 @W0
		rrr r0
		stra,r0 @W0
		loda,r0 @W0+1
		rrr r0
		stra,r0 @W0+1
	whiled r1
	retc un
