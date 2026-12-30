// Expected displayed HP are ceilings of the authoritative floats (e.g. 110.4 → 111).
// Array order is always Gale, Rook, Vale, Pip. Neither P IDs nor hull numbers are fixed.
export const crew=['Gale','Rook','Vale','Pip'];
const launch=[240,160,160,120], deposed=[0,166,117,120], recovered=[120,166,117,120];
const crossfire=[208,111,117,120], wounded=[120,134,117,120];
const start=['Helm','Cabin','Cabin','Cabin'], split=['Helm','Deck','Cabin','Cabin'];
const final=['Cabin','Helm','Cabin','Cabin'], challenge=['Cabin','Helm','Deck','Cabin'];
const rebels=['Rook','Vale'], lone=['Vale'];
const show=(photos,health,rooms,mutineers=[],selections={})=>({photos,health,rooms,mutineers,selections});
const duel={Gale:'Rook',Rook:'Gale',Pip:'Vale',Vale:'Pip'};
const attack={Vale:'Rook',Rook:'Vale'};
export const story={
  '01-crew':show(['Gale','Rook'],launch,start),
  '02-declared':show(['Gale','Rook'],launch,start,['Rook'],{Rook:'Gale'}),
  '02-hatch':show(['Rook'],launch,start,['Rook'],{Rook:'Gale'}),
  '03-duel':show(crew,launch,split,rebels,duel),
  '04-return-fire':show(['Gale','Rook','Vale'],crossfire,split,rebels,duel),
  '04-sight':show(['Gale','Rook'],crossfire,split,rebels,duel),
  '05-takeover':show(['Gale','Pip','Rook'],deposed,final),
  '05-medbay':show(['Gale'],deposed,final),
  '06-recovered':show(['Gale','Rook'],recovered,final),
  '06-refused':show(['Gale','Rook'],recovered,final),
  '07-underway':show(['Gale','Rook'],recovered,final),
  '08-challenge':show(['Rook','Vale','Gale'],recovered,challenge,lone,attack),
  '08-wounded':show(['Rook','Vale'],wounded,challenge,lone,attack),
  '08-intercept':show(['Gale','Vale','Pip'],wounded,final,lone,{Gale:'Vale',Pip:'Vale',Vale:'Gale'}),
  '09-defence':show(['Gale','Rook','Pip'],[88,134,74,120],final,lone,{Gale:'Vale',Pip:'Vale',Vale:'Gale'}),
  '10-suppressed':show(['Vale','Rook'],[88,134,0,120],final),
  '11-watch':show(['Vale','Rook'],[88,134,160,120],final)
};

export const blows=[
  ['Pip','Vale','Space',160,117,'Cabin'],['Gale','Rook','sidearm',160,111,'Helm'],
  ...[208,176,144,112,80,48,16,0].map((after,i)=>['Rook','Gale','f',240-32*i,after,'Deck']),
  ['Vale','Rook','f',166,134,'Deck'],['Vale','Gale','f',120,88,'Cabin'],
  ['Gale','Vale','Space',117,74,'Cabin'],['Pip','Vale','Space',74,31,'Cabin'],['Gale','Vale','Space',31,0,'Cabin']
];
