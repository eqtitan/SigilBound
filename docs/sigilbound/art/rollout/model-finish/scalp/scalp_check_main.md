# Bare-scalp check, main (2026-12-04)

Owner rule (MODEL_STANDARD section 4): hair covers the whole scalp to a natural hairline. Tool: `unity/Tools~/blenderforge/scalp_check.py` (rest pose; skull zone above the eye line and behind the forehead plus the back of the head; bare = the face's own skin mesh and skin-coloured texels, not the hair colour, on kit heroes; skin-coloured texels on image-to-3D heroes). Flag over 12% of the skull zone in a side or back view. **94 of 160 heroes flagged**; each was looked at on the contact sheets (flagged_1.png, flagged_2.png: magenta = counted as bare) and sorted:

## A. Bare scalp, same fault as Morwenna (57): the kit hair shell ends high (often with pale strand-card teeth), bare skull above and behind the ears and at the nape
clover 39%, imogen 39%, orla 39%, tindra 39%, ysolde 39%, hettie 39%, lyra 39%, selene 38%, isla 38%, liora 37%, seraphine 36%, ondessa 35%, solenne 35%, azura 34%, ottavia 33%, aelira 33%, pernille 31%, hilde 31%, dulcie 29%, morag 29%, greta 29%, nerys 27%, mira 27%, marisol 26%, ilsabet 26%, briar 25%, aurelia 25%, zephyrine 25%, elowen 24%, lumen 24%, tamsin 24%, thessaly 24%, tilly 23%, emeric 22%, abel 23%, ember 21%, pell 22%, vaelith 21%, mabon 18%, ivo 18%, faelan 17%, merrit 17%, wick 17%, rhea 41%, kasimir 36%, rhosyn 41%, corwin 57%, ansel 55%, nocturne 51%, clemence 43%, ysabeau 49%, hobb 38%, kaito 56%, bastian 22%, amber 27%, oswin 13%, morwenna 37%

Fix per hero: hair_cap.json hairline + hair_cap.mjs, piece_fix dropFringe, albedo_recolor "hairline" rule (Morwenna on PR #105 is the reference). Heroes with a cap, headband or small hat here (hobb, kaito, amber, oswin) show bare nape below it.

## B. Check by eye (4): short male hair whose colour sits near the skin tone; part of the magenta is hair
ignis 92%, drift 84%, brann 83%, cinder 82%

## C. Brimmed hats (6): the straw/tan brim reads as skin (false); the nape under the brim may be bare (real)
calder 54%, nell 66%, tobias 31%, wendel 30%, loam 28%, perrin 22%

## D. Bald by design (1): owner call
gorrum 55%

## E. Not a scalp fault (26): image-to-3D heroes where the colour test matches fur, feathers, animal heads, gold or armour
aurex 99%, poppy 91%, kharra 73%, fennick 71%, wenna 67%, hartwin 65%, jasper 61%, nyssa 61%, aveline 58%, lazlo 53%, morvoren 49%, tansy 46%, augustin 44%, titan 43%, rook 42%, holt 41%, crusk 38%, neve 37%, gloam 37%, brega 35%, vorgrim 35%, caspian 27%, corran 25%, barley 22%, nettle 19%, wystan 16%

Not flagged: agathe, aldric, ambrose, ashmira, astrid, auren, benedict, bram, brannoc, cole, corvan, dace, dorian, dunstan, edric, fabian, gideon, grimsby, hale, hask, hendrick, hollis, jory, juno, kaelith, kaija, kestrel, kettle, leofric, linnet, lucan, lune, maelis, malachar, marrow, mungo, nyx, obrecht, odo, oriel, perpetua, pike, pyrrhus, quill, ronan, rowan, sable, saoirse, saskia, sienna, silas, sorrel, sprig, stormbearer, tallow, talvo, thrain, ulfgar, umbra, velka, vesper, vessa, vex, wren, wynn, ysra.
