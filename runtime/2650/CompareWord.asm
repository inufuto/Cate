	extrn @W0, @W2
cseg
; CC = @W0 ? @W2 (unsigned)
cate.CompareWord: public cate.CompareWord
	ppsl H'02'          ; COM=1 (unsigned compare)
	loda,r0 @W0
	coma,r0 @W2
	retc gt
	retc lt
	loda,r0 @W0+1
	coma,r0 @W2+1
	retc un
