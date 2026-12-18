	extrn @W0, @W2
cseg
; CC = @W0 ? @W2 (signed)
cate.CompareSignedWord: public cate.CompareSignedWord
	cpsl H'02'          ; COM=0 (signed compare) for the high bytes
	loda,r0 @W0
	coma,r0 @W2
	retc gt
	retc lt
	ppsl H'02'          ; COM=1 (unsigned compare) for the low bytes
	loda,r0 @W0+1
	coma,r0 @W2+1
	retc un
