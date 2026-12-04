# Bare-scalp check, main (2026-12-04)

Owner rule (MODEL_STANDARD section 4): hair covers the whole scalp to a natural hairline. Tool: `unity/Tools~/blenderforge/scalp_check.py` (rest pose; skull zone above the eye line and behind the forehead plus the back of the head, plus round the ear per the owner's hairline reference: the sideburn in front of it, the band over its top and the strip behind it; bare = the face's own skin mesh and skin-coloured texels, not the hair colour, on kit heroes; skin-coloured texels on image-to-3D heroes). Flag over 12% of the skull zone in a side or back view and at least 20 cm2 bare. **96 of 160 heroes flagged**; each was looked at on the contact sheets (flagged_1.png, flagged_2.png: magenta = counted as bare) and sorted:

## A. Bare scalp, same fault as Morwenna (57): the kit hair shell ends high (often with pale strand-card teeth), bare skull above and behind the ears and at the nape
clover 38%, imogen 37%, orla 37%, tindra 37%, ysolde 37%, hettie 39%, lyra 37%, selene 37%, isla 36%, liora 36%, seraphine 35%, ondessa 34%, solenne 34%, azura 33%, ottavia 34%, aelira 31%, pernille 29%, hilde 28%, dulcie 27%, morag 28%, greta 28%, nerys 25%, mira 25%, marisol 25%, ilsabet 24%, briar 23%, aurelia 24%, zephyrine 23%, elowen 23%, lumen 20%, tamsin 22%, thessaly 22%, tilly 21%, emeric 20%, abel 20%, ember 20%, pell 20%, vaelith 20%, mabon 19%, ivo 16%, faelan 15%, merrit 15%, wick 15%, rhea 39%, kasimir 35%, rhosyn 40%, corwin 56%, ansel 53%, nocturne 51%, clemence 41%, ysabeau 48%, hobb 37%, kaito 55%, bastian 19%, amber 25%, oswin 13%, morwenna 35%

Fix per hero: hair_cap.json hairline + hair_cap.mjs, piece_fix dropFringe, albedo_recolor "hairline" rule (Morwenna on PR #105 is the reference). Heroes with a cap, headband or small hat here (hobb, kaito, amber, oswin) show bare nape below it.

## B. Check by eye (4): short male hair whose colour sits near the skin tone; part of the magenta is hair
ignis 93%, drift 84%, brann 83%, cinder 81%

## C. Brimmed hats (6): the straw/tan brim reads as skin (false); the nape under the brim may be bare (real)
calder 53%, nell 67%, tobias 31%, wendel 29%, loam 28%, perrin 22%

## D. Bald by design (1): owner call
gorrum 56%

## E. Not a scalp fault (28): image-to-3D heroes where the colour test matches fur, feathers, animal heads, gold or armour
aurex 99%, poppy 91%, kharra 74%, fennick 71%, wenna 67%, hartwin 65%, jasper 61%, nyssa 57%, aveline 57%, lazlo 50%, morvoren 47%, tansy 46%, augustin 44%, titan 43%, rook 42%, holt 41%, crusk 38%, neve 36%, gloam 37%, brega 35%, vorgrim 37%, caspian 27%, corran 25%, barley 20%, nettle 21%, wystan 16%, obrecht 13%, saskia 36%

Not flagged: agathe, aldric, ambrose, ashmira, astrid, auren, benedict, bram, brannoc, cole, corvan, dace, dorian, dunstan, edric, fabian, gideon, grimsby, hale, hask, hendrick, hollis, jory, juno, kaelith, kaija, kestrel, kettle, leofric, linnet, lucan, lune, maelis, malachar, marrow, mungo, nyx, odo, oriel, perpetua, pike, pyrrhus, quill, ronan, rowan, sable, saoirse, sienna, silas, sorrel, sprig, stormbearer, tallow, talvo, thrain, ulfgar, umbra, velka, vesper, vessa, vex, wren, wynn, ysra.
