# Model audit against MODEL_STANDARD.md

Run 2026-12-01 on main ed28fc6 with `node unity/Tools~/models/model_audit.mjs --skip aveline,corran,benedict,perpetua,saskia` (heroes in open PRs #18 and #22 are skipped). Order: Legendary, Epic, Rare, Common; most failures first.

The audit finds **candidates**: each flagged hero is looked at in the game before anything changes (MODEL_STANDARD rule 8, L008). "floating pieces" = a separate piece more than 1 cm from any other piece; "blended props" = a hand-held piece under 95% on one bone; "holes" = open edges on an image-to-3D body above 3%.

```
Legendary aldric      FAIL floating pieces 3, blended props 2
Legendary aurex       FAIL floating pieces 3, holes 4.5%  [image-to-3D (welded at build)]
Legendary aveline     SKIP (open PR)  [image-to-3D (welded at build)]
Legendary gloam       FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Legendary hartwin     FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Legendary leofric     FAIL floating pieces 2, blended props 2
Legendary nyssa       FAIL blended props 1, no face lock  [image-to-3D (welded at build)]
Legendary obrecht     FAIL blended props 5, holes 3.7%  [image-to-3D (welded at build)]
Legendary pyrrhus     FAIL floating pieces 2, blended props 2
Legendary stormbearer FAIL floating pieces 3, blended props 2
Legendary vaelith     FAIL floating pieces 1, blended props 2
Legendary vex         FAIL floating pieces 1, thigh L/R 10.29  [image-to-3D (welded at build)]
Legendary aelira      FAIL floating pieces 4
Legendary azura       FAIL floating pieces 1
Legendary clemence    FAIL floating pieces 1
Legendary ilsabet     FAIL floating pieces 2
Legendary kharra      FAIL floating pieces 1  [image-to-3D (welded at build)]
Legendary morvoren    FAIL floating pieces 3  [image-to-3D (welded at build)]
Legendary nocturne    FAIL floating pieces 2
Legendary ondessa     FAIL floating pieces 1
Legendary seraphine   FAIL floating pieces 3
Legendary ulfgar      FAIL blended props 2
Legendary vessa       FAIL thigh L/R 99.00  [image-to-3D (welded at build)]
Legendary zephyrine   FAIL floating pieces 2
Legendary kaelith     ok
Legendary morwenna    ok
Legendary solenne     ok
Legendary vorgrim     ok  [image-to-3D (welded at build)]
Legendary wick        ok
Epic      saskia      SKIP (open PR)  [image-to-3D (welded at build)]
Epic      augustin    FAIL floating pieces 2, no face lock  [image-to-3D (welded at build)]
Epic      lune        FAIL floating pieces 4, holes 3.3%  [image-to-3D (welded at build)]
Epic      marrow      FAIL floating pieces 2, thigh L/R 3.34  [image-to-3D (welded at build)]
Epic      oswin       FAIL floating pieces 2, blended props 1
Epic      astrid      FAIL floating pieces 4  [image-to-3D (welded at build)]
Epic      bastian     FAIL floating pieces 3
Epic      brann       FAIL floating pieces 1
Epic      calder      FAIL floating pieces 3
Epic      caspian     FAIL floating pieces 3  [image-to-3D (welded at build)]
Epic      cinder      FAIL floating pieces 3
Epic      elowen      FAIL floating pieces 1
Epic      fabian      FAIL floating pieces 2
Epic      faelan      FAIL floating pieces 4
Epic      gideon      FAIL blended props 2
Epic      hendrick    FAIL blended props 2
Epic      hilde       FAIL floating pieces 1
Epic      kaija       FAIL floating pieces 1
Epic      kasimir     FAIL blended props 2
Epic      liora       FAIL floating pieces 5
Epic      lucan       FAIL blended props 2
Epic      maelis      FAIL floating pieces 1  [image-to-3D (welded at build)]
Epic      oriel       FAIL blended props 1
Epic      ottavia     FAIL floating pieces 1
Epic      sable       FAIL blended props 1
Epic      talvo       FAIL floating pieces 1  [image-to-3D (welded at build)]
Epic      thessaly    FAIL floating pieces 5
Epic      tindra      FAIL floating pieces 2
Epic      wendel      FAIL floating pieces 5
Epic      ysabeau     FAIL floating pieces 2
Epic      ysra        FAIL floating pieces 1
Epic      ambrose     ok
Epic      aurelia     ok
Epic      auren       ok
Epic      crusk       ok  [image-to-3D (welded at build)]
Epic      ignis       ok
Epic      imogen      ok
Epic      kaito       ok
Epic      lyra        ok
Epic      malachar    ok
Epic      rowan       ok
Epic      selene      ok
Epic      thrain      ok
Epic      umbra       ok
Epic      wystan      ok  [image-to-3D (welded at build)]
Rare      corran      SKIP (open PR)  [image-to-3D (welded at build)]
Rare      brega       FAIL floating pieces 1, thigh L/R 0.31  [image-to-3D (welded at build)]
Rare      ivo         FAIL floating pieces 2, blended props 1
Rare      lumen       FAIL floating pieces 1, blended props 2
Rare      perpetua    SKIP (open PR)  [image-to-3D (welded at build)]
Rare      silas       FAIL floating pieces 2, blended props 2
Rare      wenna       FAIL floating pieces 4, holes 3.5%  [image-to-3D (welded at build)]
Rare      agathe      FAIL floating pieces 6
Rare      ansel       FAIL floating pieces 1
Rare      benedict    SKIP (open PR)  [image-to-3D (welded at build)]
Rare      briar       FAIL floating pieces 1
Rare      dorian      FAIL floating pieces 2
Rare      dunstan     FAIL blended props 1
Rare      edric       FAIL floating pieces 1
Rare      ember       FAIL floating pieces 3
Rare      fennick     FAIL floating pieces 4  [image-to-3D (welded at build)]
Rare      gorrum      FAIL blended props 1
Rare      grimsby     FAIL floating pieces 14
Rare      hale        FAIL floating pieces 1
Rare      hask        FAIL blended props 1
Rare      kestrel     FAIL floating pieces 2
Rare      lazlo       FAIL no face lock  [image-to-3D (welded at build)]
Rare      linnet      FAIL floating pieces 3
Rare      mabon       FAIL floating pieces 1
Rare      marisol     FAIL floating pieces 1
Rare      mungo       FAIL floating pieces 1
Rare      neve        FAIL floating pieces 1  [image-to-3D (welded at build)]
Rare      nyx         FAIL floating pieces 1
Rare      orla        FAIL floating pieces 1
Rare      pike        FAIL floating pieces 8
Rare      quill       FAIL floating pieces 2
Rare      rhea        FAIL floating pieces 2
Rare      rhosyn      FAIL floating pieces 1
Rare      saoirse     FAIL floating pieces 1
Rare      sienna      FAIL floating pieces 1
Rare      sorrel      FAIL floating pieces 2
Rare      tamsin      FAIL floating pieces 2
Rare      tobias      FAIL floating pieces 4
Rare      vesper      FAIL floating pieces 1
Rare      ysolde      FAIL floating pieces 1
Rare      amber       ok
Rare      corvan      ok
Rare      corwin      ok
Rare      emeric      ok
Rare      holt        ok  [image-to-3D (welded at build)]
Rare      jasper      ok  [image-to-3D (welded at build)]
Rare      juno        ok
Rare      nerys       ok
Rare      velka       ok
Rare      wynn        ok
Common    barley      FAIL floating pieces 4, holes 3.8%  [image-to-3D (welded at build)]
Common    hobb        FAIL floating pieces 1, blended props 1
Common    merrit      FAIL floating pieces 4, blended props 1
Common    nell        FAIL blended props 1, holes 3.6%  [image-to-3D (welded at build)]
Common    nettle      FAIL floating pieces 2, holes 3.7%  [image-to-3D (welded at build)]
Common    odo         FAIL floating pieces 4, holes 3.5%  [image-to-3D (welded at build)]
Common    poppy       FAIL floating pieces 1, no face lock  [image-to-3D (welded at build)]
Common    rook        FAIL floating pieces 3, thigh L/R 3.08  [image-to-3D (welded at build)]
Common    tallow      FAIL floating pieces 2, blended props 1
Common    abel        FAIL floating pieces 1
Common    bram        FAIL floating pieces 2
Common    brannoc     FAIL floating pieces 1  [image-to-3D (welded at build)]
Common    clover      FAIL floating pieces 1
Common    cole        FAIL floating pieces 2
Common    dace        FAIL floating pieces 2
Common    dulcie      FAIL floating pieces 1
Common    hollis      FAIL floating pieces 4
Common    isla        FAIL floating pieces 1
Common    jory        FAIL floating pieces 2
Common    kettle      FAIL floating pieces 2
Common    mira        FAIL floating pieces 3
Common    morag       FAIL floating pieces 7
Common    perrin      FAIL floating pieces 8
Common    ronan       FAIL floating pieces 3
Common    tansy       FAIL no face lock  [image-to-3D (welded at build)]
Common    tilly       FAIL floating pieces 5
Common    wren        FAIL floating pieces 6
Common    drift       ok
Common    greta       ok
Common    hettie      ok
Common    loam        ok
Common    pell        ok
Common    pernille    ok
Common    sprig       ok
SUMMARY Legendary 23/29 failing · Epic 30/45 failing · Rare 37/50 failing · Common 27/34 failing
```
