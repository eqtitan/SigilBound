# Model audit against MODEL_STANDARD.md

Run 2026-12-01 on main ed28fc6 with `node unity/Tools~/models/model_audit.mjs --skip aveline,corran,benedict,perpetua,saskia` (heroes in open PRs #18 and #22 are skipped). Order: Legendary, Epic, Rare, Common; most failures first.

The audit finds **candidates**: each flagged hero is looked at in the game before anything changes (MODEL_STANDARD rule 8, L008). "floating pieces" = a separate piece more than 1 cm from any other piece; "blended props" = a hand-held piece under 95% on one bone; "holes" = open edges on any hero's body above 3%.

```
Legendary aldric      FAIL floating pieces 3, blended props 2
Legendary leofric     FAIL floating pieces 2, blended props 2, holes 17.4%
Legendary pyrrhus     FAIL floating pieces 2, blended props 2, holes 16.8%
Legendary stormbearer FAIL floating pieces 3, blended props 2, holes 18.3%
Legendary vaelith     FAIL floating pieces 1, blended props 2, holes 21.7%
Legendary aldric      FAIL floating pieces 3, blended props 2
Legendary aurex       FAIL floating pieces 3, holes 4.5%  [image-to-3D (welded at build)]
Legendary aveline     SKIP (open PR)  [image-to-3D (welded at build)]
Legendary azura       FAIL floating pieces 1, holes 15.2%
Legendary gloam       FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Legendary hartwin     FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Legendary nyssa       FAIL blended props 1, no face lock  [image-to-3D (welded at build)]
Legendary obrecht     FAIL blended props 5, holes 3.7%  [image-to-3D (welded at build)]
Legendary ondessa     FAIL floating pieces 1, holes 5.3%
Legendary ulfgar      FAIL blended props 2, holes 19.4%
Legendary vex         FAIL floating pieces 1, thigh L/R 10.29  [image-to-3D (welded at build)]
Legendary zephyrine   FAIL floating pieces 2, holes 3.5%
Legendary aelira      FAIL floating pieces 4
Legendary clemence    FAIL floating pieces 1
Legendary ilsabet     FAIL floating pieces 2
Legendary kharra      FAIL floating pieces 1  [image-to-3D (welded at build)]
Legendary morvoren    FAIL floating pieces 3  [image-to-3D (welded at build)]
Legendary nocturne    FAIL floating pieces 2
Legendary seraphine   FAIL floating pieces 3
Legendary solenne     FAIL holes 19.4%
Legendary vessa       FAIL thigh L/R 99.00  [image-to-3D (welded at build)]
Legendary kaelith     ok
Legendary morwenna    ok
Legendary vorgrim     ok  [image-to-3D (welded at build)]
Legendary wick        ok
Epic      oswin       FAIL floating pieces 2, blended props 1, holes 12.3%
Epic      saskia      SKIP (open PR)  [image-to-3D (welded at build)]
Epic      augustin    FAIL floating pieces 2, no face lock  [image-to-3D (welded at build)]
Epic      brann       FAIL floating pieces 1, holes 12.5%
Epic      calder      FAIL floating pieces 3, holes 5.4%
Epic      cinder      FAIL floating pieces 3, holes 7.2%
Epic      elowen      FAIL floating pieces 1, holes 15.7%
Epic      faelan      FAIL floating pieces 4, holes 13.9%
Epic      gideon      FAIL blended props 2, holes 18.5%
Epic      hendrick    FAIL blended props 2, holes 20.0%
Epic      kasimir     FAIL blended props 2, holes 21.3%
Epic      lucan       FAIL blended props 2, holes 19.1%
Epic      lune        FAIL floating pieces 4, holes 3.3%  [image-to-3D (welded at build)]
Epic      marrow      FAIL floating pieces 2, thigh L/R 3.34  [image-to-3D (welded at build)]
Epic      thessaly    FAIL floating pieces 5, holes 15.1%
Epic      tindra      FAIL floating pieces 2, holes 9.9%
Epic      ysabeau     FAIL floating pieces 2, holes 8.3%
Epic      ysra        FAIL floating pieces 1, holes 17.3%
Epic      astrid      FAIL floating pieces 4  [image-to-3D (welded at build)]
Epic      bastian     FAIL floating pieces 3
Epic      caspian     FAIL floating pieces 3  [image-to-3D (welded at build)]
Epic      fabian      FAIL floating pieces 2
Epic      hilde       FAIL floating pieces 1
Epic      kaija       FAIL floating pieces 1
Epic      kaito       FAIL holes 12.9%
Epic      liora       FAIL floating pieces 5
Epic      maelis      FAIL floating pieces 1  [image-to-3D (welded at build)]
Epic      malachar    FAIL holes 3.6%
Epic      oriel       FAIL blended props 1
Epic      ottavia     FAIL floating pieces 1
Epic      rowan       FAIL holes 17.8%
Epic      sable       FAIL blended props 1
Epic      talvo       FAIL floating pieces 1  [image-to-3D (welded at build)]
Epic      thrain      FAIL holes 4.0%
Epic      wendel      FAIL floating pieces 5
Epic      ambrose     ok
Epic      aurelia     ok
Epic      auren       ok
Epic      crusk       ok  [image-to-3D (welded at build)]
Epic      ignis       ok
Epic      imogen      ok
Epic      lyra        ok
Epic      selene      ok
Epic      umbra       ok
Epic      wystan      ok  [image-to-3D (welded at build)]
Rare      corran      SKIP (open PR)  [image-to-3D (welded at build)]
Rare      silas       FAIL floating pieces 2, blended props 2, holes 12.0%
Rare      agathe      FAIL floating pieces 6, holes 6.3%
Rare      brega       FAIL floating pieces 1, thigh L/R 0.31  [image-to-3D (welded at build)]
Rare      briar       FAIL floating pieces 1, holes 17.3%
Rare      dorian      FAIL floating pieces 2, holes 16.0%
Rare      gorrum      FAIL blended props 1, holes 13.7%
Rare      grimsby     FAIL floating pieces 14, holes 4.6%
Rare      hask        FAIL blended props 1, holes 13.0%
Rare      ivo         FAIL floating pieces 2, blended props 1
Rare      kestrel     FAIL floating pieces 2, holes 11.9%
Rare      linnet      FAIL floating pieces 3, holes 14.9%
Rare      lumen       FAIL floating pieces 1, blended props 2
Rare      marisol     FAIL floating pieces 1, holes 4.4%
Rare      nyx         FAIL floating pieces 1, holes 14.9%
Rare      perpetua    SKIP (open PR)  [image-to-3D (welded at build)]
Rare      pike        FAIL floating pieces 8, holes 7.0%
Rare      rhea        FAIL floating pieces 2, holes 14.7%
Rare      rhosyn      FAIL floating pieces 1, holes 12.3%
Rare      saoirse     FAIL floating pieces 1, holes 11.5%
Rare      sienna      FAIL floating pieces 1, holes 15.7%
Rare      sorrel      FAIL floating pieces 2, holes 5.8%
Rare      tamsin      FAIL floating pieces 2, holes 17.7%
Rare      tobias      FAIL floating pieces 4, holes 5.1%
Rare      vesper      FAIL floating pieces 1, holes 17.3%
Rare      wenna       FAIL floating pieces 4, holes 3.5%  [image-to-3D (welded at build)]
Rare      ysolde      FAIL floating pieces 1, holes 10.3%
Rare      amber       FAIL holes 16.7%
Rare      ansel       FAIL floating pieces 1
Rare      benedict    SKIP (open PR)  [image-to-3D (welded at build)]
Rare      dunstan     FAIL blended props 1
Rare      edric       FAIL floating pieces 1
Rare      ember       FAIL floating pieces 3
Rare      emeric      FAIL holes 12.5%
Rare      fennick     FAIL floating pieces 4  [image-to-3D (welded at build)]
Rare      hale        FAIL floating pieces 1
Rare      lazlo       FAIL no face lock  [image-to-3D (welded at build)]
Rare      mabon       FAIL floating pieces 1
Rare      mungo       FAIL floating pieces 1
Rare      nerys       FAIL holes 5.8%
Rare      neve        FAIL floating pieces 1  [image-to-3D (welded at build)]
Rare      orla        FAIL floating pieces 1
Rare      quill       FAIL floating pieces 2
Rare      wynn        FAIL holes 13.5%
Rare      corvan      ok
Rare      corwin      ok
Rare      holt        ok  [image-to-3D (welded at build)]
Rare      jasper      ok  [image-to-3D (welded at build)]
Rare      juno        ok
Rare      velka       ok
Common    hobb        FAIL floating pieces 1, blended props 1, holes 9.5%
Common    merrit      FAIL floating pieces 4, blended props 1, holes 10.0%
Common    abel        FAIL floating pieces 1, holes 7.0%
Common    barley      FAIL floating pieces 4, holes 3.8%  [image-to-3D (welded at build)]
Common    bram        FAIL floating pieces 2, holes 5.8%
Common    clover      FAIL floating pieces 1, holes 6.1%
Common    cole        FAIL floating pieces 2, holes 5.8%
Common    dace        FAIL floating pieces 2, holes 5.2%
Common    dulcie      FAIL floating pieces 1, holes 5.8%
Common    hollis      FAIL floating pieces 4, holes 5.4%
Common    isla        FAIL floating pieces 1, holes 6.1%
Common    jory        FAIL floating pieces 2, holes 5.7%
Common    kettle      FAIL floating pieces 2, holes 5.2%
Common    mira        FAIL floating pieces 3, holes 20.9%
Common    morag       FAIL floating pieces 7, holes 5.8%
Common    nell        FAIL blended props 1, holes 3.6%  [image-to-3D (welded at build)]
Common    nettle      FAIL floating pieces 2, holes 3.7%  [image-to-3D (welded at build)]
Common    odo         FAIL floating pieces 4, holes 3.5%  [image-to-3D (welded at build)]
Common    perrin      FAIL floating pieces 8, holes 10.0%
Common    poppy       FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Common    ronan       FAIL floating pieces 3, holes 3.6%
Common    rook        FAIL floating pieces 3, thigh L/R 3.08  [image-to-3D (welded at build)]
Common    tallow      FAIL floating pieces 2, blended props 1
Common    tilly       FAIL floating pieces 5, holes 5.8%
Common    wren        FAIL floating pieces 6, holes 17.3%
Common    brannoc     FAIL floating pieces 1  [image-to-3D (welded at build)]
Common    drift       FAIL holes 4.2%
Common    greta       FAIL holes 5.8%
Common    hettie      FAIL holes 6.1%
Common    loam        FAIL holes 7.0%
Common    pernille    FAIL holes 5.8%
Common    tansy       FAIL no face lock  [image-to-3D (welded at build)]
Common    pell        ok
Common    sprig       ok
SUMMARY Legendary 24/29 failing · Epic 34/45 failing · Rare 41/50 failing · Common 32/34 failing
```
