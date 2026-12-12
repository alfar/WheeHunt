-- The first ten physical recipes (draft content), kept as public blueprints in two languages. There is no "recipe" concept:
-- they are ordinary blueprints with details (age, preparation, materials and tools as rows in blueprint_materials) that are
-- public. Originally generated from catalogue/recipes/*.json, since removed from the repository.
--
-- Run once against the WheeHunts database, with the id of the author account that should own them:
--   psql -d wheehunts -v owner=<your user id> -f db/recipe-blueprints.sql
-- The owner edits them in the normal blueprint editor; every other author can list, add and merge them but not change them.
-- Each recipe is one blueprint per language, with fixed ids. Running the script again leaves existing rows alone (so your
-- edits stay); to reload one, delete its row from plans first (its scene goes with it) and run the script again.

BEGIN;

-- braille-message (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('17befba0-7188-593c-7e06-02de1eb9c422', :'owner'::uuid, 'Braille-besked', 'En besked med punktskrift på papir. Børnene tyder den med en tabel. Systemet tjekker ikke noget undervejs.', 'da', 'd44d5379-b39c-6590-5f51-8b0516543b64', '[]', '[]', '{}', now(), now(), 'blueprint', 'd44d5379-b39c-6590-5f51-8b0516543b64', 'd44d5379-b39c-6590-5f51-8b0516543b64', TRUE, 8, 14, 25, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('d44d5379-b39c-6590-5f51-8b0516543b64', 'Braille-besked', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print beskeden med punktskrift og tabellen. Læg dem på karton, hvis de skal ligge ude. Tjek, at hvert tegn er rigtigt, især æ, ø og å."}},{"id":"place","section":"setup","type":"text","config":{"text":"Gem beskeden på stedet. Den er ren tekst: der er ingen kode at taste ind før til sidst."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene tyder beskeden på papir og skriver ordet i appen. Hjælp i trin: 1) sig, at prikkerne er bogstaver, 2) vis tabellen, 3) sig ordet."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Læg arkene tilbage. Print nye, hvis de er beskidte eller revet itu."}}]$j$::jsonb, '17befba0-7188-593c-7e06-02de1eb9c422')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '17befba0-7188-593c-7e06-02de1eb9c422'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('paper', 'Material', 2, FALSE), ('card-stock', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '17befba0-7188-593c-7e06-02de1eb9c422'::uuid);

-- braille-message (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('962bd8a1-a137-f679-6ef1-342f62f585df', :'owner'::uuid, 'Braille message', 'A message in braille on paper. The children decode it with a table. The system checks nothing along the way.', 'en', '7acddf1f-34ca-d617-25c4-9f28e41d21dc', '[]', '[]', '{}', now(), now(), 'blueprint', '7acddf1f-34ca-d617-25c4-9f28e41d21dc', '7acddf1f-34ca-d617-25c4-9f28e41d21dc', TRUE, 8, 14, 25, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('7acddf1f-34ca-d617-25c4-9f28e41d21dc', 'Braille message', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print the braille message and the table. Put them on card stock if they will be left outside. Check every character, especially æ, ø and å."}},{"id":"place","section":"setup","type":"text","config":{"text":"Hide the message at the place. It is plain content: there is no code to enter until the end."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children decode the message on paper and enter the word in the app. Help in steps: 1) tell them the dots are letters, 2) show the table, 3) tell them the word."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put the sheets back. Print new ones if they are dirty or torn."}}]$j$::jsonb, '962bd8a1-a137-f679-6ef1-342f62f585df')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '962bd8a1-a137-f679-6ef1-342f62f585df'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('paper', 'Material', 2, FALSE), ('card-stock', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '962bd8a1-a137-f679-6ef1-342f62f585df'::uuid);

-- cd-cover-audio-clue (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('7ddc16a7-ed3c-7df3-dd9d-c9b1aea5c850', :'owner'::uuid, 'CD-cover med lydspor', 'Et CD-cover med ledetråde på siderne og en hængelås gennem et hul. Inde i ligger en cd med en optagelse, der fortæller, hvor næste QR-kode er.', 'da', '97d01da1-83aa-e1f2-433e-6f270a6ebca2', '[]', '[]', '{}', now(), now(), 'blueprint', '97d01da1-83aa-e1f2-433e-6f270a6ebca2', '97d01da1-83aa-e1f2-433e-6f270a6ebca2', TRUE, 8, 14, 60, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('97d01da1-83aa-e1f2-433e-6f270a6ebca2', 'CD-cover med lydspor', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print indlægget med ledetråde på siderne og sporlisten på bagsiden, og klip det til."}},{"id":"safety","section":"setup","type":"text","config":{"text":"Sikkerhed: Kun voksne bruger boremaskinen. Bor et hul gennem coveret, så låsebøjlen kan komme igennem, og slib kanten, så den ikke er skarp."}},{"id":"burn","section":"setup","type":"text","config":{"text":"Indtal og brænd en optagelse, der fortæller, hvor næste QR-kode gemmer sig. Læg cd'en i coveret, sæt låsen i hullet, og stil koden."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene skal finde koden i ledetrådene på coverets sider og bagsiden. Hjælp i trin: 1) vis dem siden med ledetråden, 2) forklar sporlisten, 3) sig koden. Når låsen er åben, skal de bruge en cd-afspiller."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Læg cd'en tilbage, luk låsen og stil koden om. Tjek, at cd'en kan afspilles."}}]$j$::jsonb, '7ddc16a7-ed3c-7df3-dd9d-c9b1aea5c850')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '7ddc16a7-ed3c-7df3-dd9d-c9b1aea5c850'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('cd-case', 'Material', 1, FALSE), ('blank-cd', 'Material', 1, FALSE), ('padlock-4-digit', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('printer', 'Tool', 1, FALSE), ('drill', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('cd-burner', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '7ddc16a7-ed3c-7df3-dd9d-c9b1aea5c850'::uuid);

-- cd-cover-audio-clue (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('277ade49-d148-e373-97a7-0dec545d67cc', :'owner'::uuid, 'CD case with an audio clue', 'A CD case with hints on its sides and a padlock through a drilled hole. Inside is a CD with a recording that tells where the next QR code is.', 'en', 'fc25cc85-7ea7-ee06-286b-f044777827ad', '[]', '[]', '{}', now(), now(), 'blueprint', 'fc25cc85-7ea7-ee06-286b-f044777827ad', 'fc25cc85-7ea7-ee06-286b-f044777827ad', TRUE, 8, 14, 60, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('fc25cc85-7ea7-ee06-286b-f044777827ad', 'CD case with an audio clue', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print the inlay with the hints on its sides and the track list on the back, and cut it to size."}},{"id":"safety","section":"setup","type":"text","config":{"text":"Safety: only adults use the drill. Drill a hole through the case so the padlock shackle fits, and smooth the edge so it is not sharp."}},{"id":"burn","section":"setup","type":"text","config":{"text":"Record and burn a message that tells where the next QR code is hidden. Put the CD in the case, put the lock through the hole and set the code."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children must find the code in the hints on the sides and the back of the case. Help in steps: 1) show them the side with the hint, 2) explain the track list, 3) tell them the code. When the lock is open they need a CD player."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put the CD back, close the lock and change the code. Check that the CD plays."}}]$j$::jsonb, '277ade49-d148-e373-97a7-0dec545d67cc')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '277ade49-d148-e373-97a7-0dec545d67cc'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('cd-case', 'Material', 1, FALSE), ('blank-cd', 'Material', 1, FALSE), ('padlock-4-digit', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('printer', 'Tool', 1, FALSE), ('drill', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('cd-burner', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '277ade49-d148-e373-97a7-0dec545d67cc'::uuid);

-- chessboard-position (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('45c62785-6190-0d7f-4c00-275d4c9478d7', :'owner'::uuid, 'Skakbræt med en stilling', 'En stilling på et skakbræt, hvor markerede felter eller brikker danner et ord eller en kode.', 'da', '89733556-87f4-d3e3-0799-7b833eb4ff54', '[]', '[]', '{}', now(), now(), 'blueprint', '89733556-87f4-d3e3-0799-7b833eb4ff54', '89733556-87f4-d3e3-0799-7b833eb4ff54', TRUE, 8, 14, 15, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('89733556-87f4-d3e3-0799-7b833eb4ff54', 'Skakbræt med en stilling', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Stil brikkerne, så stillingen giver ordet (for eksempel et bogstav pr. markeret felt), og tag et billede af den. Skriv ned, hvordan stillingen læses."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene aflæser stillingen. Antag ikke, at de kan skaknotation. Hjælp i trin: 1) fortæl, hvad der skal læses, 2) vis læseretningen, 3) sig ordet."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Stil stillingen op igen efter billedet, og tæl brikkerne."}}]$j$::jsonb, '45c62785-6190-0d7f-4c00-275d4c9478d7')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '45c62785-6190-0d7f-4c00-275d4c9478d7'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('chessboard', 'Material', 1, FALSE), ('paper', 'Material', 1, TRUE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '45c62785-6190-0d7f-4c00-275d4c9478d7'::uuid);

-- chessboard-position (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('5004ea90-3176-fa04-eb0f-6569cb59ddc3', :'owner'::uuid, 'Chessboard position', 'A position on a chessboard where marked squares or pieces give a word or a code.', 'en', 'd9ecf67c-ebbb-5f2a-95fd-a420040a4351', '[]', '[]', '{}', now(), now(), 'blueprint', 'd9ecf67c-ebbb-5f2a-95fd-a420040a4351', 'd9ecf67c-ebbb-5f2a-95fd-a420040a4351', TRUE, 8, 14, 15, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('d9ecf67c-ebbb-5f2a-95fd-a420040a4351', 'Chessboard position', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Set up the pieces so the position gives the word (for example one letter per marked square) and take a photo of it. Write down how to read the position."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children read the position. Do not assume they know chess notation. Help in steps: 1) tell them what to read, 2) show the reading direction, 3) tell them the word."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Set the position up again from the photo and count the pieces."}}]$j$::jsonb, '5004ea90-3176-fa04-eb0f-6569cb59ddc3')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '5004ea90-3176-fa04-eb0f-6569cb59ddc3'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('chessboard', 'Material', 1, FALSE), ('paper', 'Material', 1, TRUE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '5004ea90-3176-fa04-eb0f-6569cb59ddc3'::uuid);

-- hidden-qr-card (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('a9e094c1-0f00-6d34-c25d-d6388035d22f', :'owner'::uuid, 'Skjult QR-kort', 'Et printet QR-kort gemt på et sted. At scanne det er beviset for, at børnene er nået frem.', 'da', '32294952-59bb-303d-2e86-d50682d91d27', '[]', '[]', '{}', now(), now(), 'blueprint', '32294952-59bb-303d-2e86-d50682d91d27', '32294952-59bb-303d-2e86-d50682d91d27', TRUE, 4, 14, 15, TRUE, 'qr-entry')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('32294952-59bb-303d-2e86-d50682d91d27', 'Skjult QR-kort', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print kortet i den anbefalede størrelse, uden at skalere det, og klip det ud. Test, at telefonen scanner det, før du gemmer det."}},{"id":"place","section":"setup","type":"text","config":{"text":"Gem kortet på stedet. Tape det fast, hvis det kan blæse væk, og tag et billede af gemmestedet til hjælpetrinnet."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene scanner kortet med telefonen. Hjælp i trin: 1) sig, hvilket rum eller område kortet er i, 2) vis dem billedet af gemmestedet, 3) hent kortet til dem."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Læg kortet tilbage på gemmestedet og tjek, at det stadig kan scannes."}}]$j$::jsonb, 'a9e094c1-0f00-6d34-c25d-d6388035d22f')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), 'a9e094c1-0f00-6d34-c25d-d6388035d22f'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('card-stock', 'Material', 1, FALSE), ('adhesive-tape', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('smartphone', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = 'a9e094c1-0f00-6d34-c25d-d6388035d22f'::uuid);

-- hidden-qr-card (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('7d229b2e-6e9c-df2e-47e3-44b7b9b59b6b', :'owner'::uuid, 'Hidden QR card', 'A printed QR card hidden at a place. Scanning it is the proof that the children have arrived.', 'en', 'd0ffc76f-3ffb-8d4d-60a2-59ac6d2e26d1', '[]', '[]', '{}', now(), now(), 'blueprint', 'd0ffc76f-3ffb-8d4d-60a2-59ac6d2e26d1', 'd0ffc76f-3ffb-8d4d-60a2-59ac6d2e26d1', TRUE, 4, 14, 15, TRUE, 'qr-entry')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('d0ffc76f-3ffb-8d4d-60a2-59ac6d2e26d1', 'Hidden QR card', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print the card at the recommended size, without scaling it, and cut it out. Check that a phone scans it before you hide it."}},{"id":"place","section":"setup","type":"text","config":{"text":"Hide the card at the place. Tape it down if it could blow away, and take a photo of the hiding place for the hint."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children scan the card with the phone. Help in steps: 1) tell them which room or area the card is in, 2) show them the photo of the hiding place, 3) fetch the card for them."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put the card back at the hiding place and check that it still scans."}}]$j$::jsonb, '7d229b2e-6e9c-df2e-47e3-44b7b9b59b6b')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '7d229b2e-6e9c-df2e-47e3-44b7b9b59b6b'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('card-stock', 'Material', 1, FALSE), ('adhesive-tape', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('smartphone', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '7d229b2e-6e9c-df2e-47e3-44b7b9b59b6b'::uuid);

-- letter-envelopes (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('16b926d7-0c7a-094b-caae-8da9e2bd6df5', :'owner'::uuid, 'Bogstaver i konvolutter', 'Et bogstav i en konvolut pr. sted. Når alle er samlet, danner bogstaverne det sidste ord.', 'da', 'f49e5ebe-ac77-6df6-a500-48f2807a024a', '[]', '[]', '{}', now(), now(), 'blueprint', 'f49e5ebe-ac77-6df6-a500-48f2807a024a', 'f49e5ebe-ac77-6df6-a500-48f2807a024a', TRUE, 5, 14, 20, FALSE, 'letter')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('f49e5ebe-ac77-6df6-a500-48f2807a024a', 'Bogstaver i konvolutter', NULL, 'Physical', NULL, '[]', $j$[{"id":"prepare","section":"setup","type":"text","config":{"text":"Skriv ét bogstav på hvert stykke papir, og læg dem i hver sin konvolut. Nummerér konvolutterne på bagsiden, så du kan holde styr på rækkefølgen."}},{"id":"place","section":"setup","type":"text","config":{"text":"Skjul en konvolut på hvert sted, og skriv ned, hvilket bogstav der er hvor."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene åbner konvolutten og skriver bogstavet i appen. Hjælp i trin: 1) fortæl, hvor mange bogstaver der er i alt, 2) fortæl, hvor mange de mangler, 3) sig ordet, hvis de har næsten alle."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Konvolutterne er brugt op og skal skrives igen til næste gang. Skaf nye konvolutter og papir."}}]$j$::jsonb, '16b926d7-0c7a-094b-caae-8da9e2bd6df5')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '16b926d7-0c7a-094b-caae-8da9e2bd6df5'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('envelope', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('marker-pen', 'Material', 1, FALSE), ('scissors', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '16b926d7-0c7a-094b-caae-8da9e2bd6df5'::uuid);

-- letter-envelopes (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('0e617f7c-be79-8b79-43a2-df92b7fc3cd4', :'owner'::uuid, 'Letters in envelopes', 'One letter in an envelope per place. Once all are collected, the letters spell the final word.', 'en', 'dabbe539-bcf7-0987-8766-496a7f29044e', '[]', '[]', '{}', now(), now(), 'blueprint', 'dabbe539-bcf7-0987-8766-496a7f29044e', 'dabbe539-bcf7-0987-8766-496a7f29044e', TRUE, 5, 14, 20, FALSE, 'letter')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('dabbe539-bcf7-0987-8766-496a7f29044e', 'Letters in envelopes', NULL, 'Physical', NULL, '[]', $j$[{"id":"prepare","section":"setup","type":"text","config":{"text":"Write one letter on each piece of paper and put each in its own envelope. Number the envelopes on the back so you keep track of the order."}},{"id":"place","section":"setup","type":"text","config":{"text":"Hide one envelope at each place and write down which letter is where."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children open the envelope and enter the letter in the app. Help in steps: 1) tell them how many letters there are in total, 2) tell them how many they are missing, 3) tell them the word if they have almost all of them."}},{"id":"reset","section":"reset","type":"text","config":{"text":"The envelopes are used up and have to be written again for next time. Get new envelopes and paper."}}]$j$::jsonb, '0e617f7c-be79-8b79-43a2-df92b7fc3cd4')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '0e617f7c-be79-8b79-43a2-df92b7fc3cd4'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('envelope', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('marker-pen', 'Material', 1, FALSE), ('scissors', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '0e617f7c-be79-8b79-43a2-df92b7fc3cd4'::uuid);

-- microcomputer-password (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('1c1e845e-fb1f-ca5b-145e-17de01173119', :'owner'::uuid, 'Mikrocomputer med adgangskode', 'En mikrocomputer, der viser en adgangskode, når børnene gør noget bestemt, for eksempel ryster den eller trykker på en knap.', 'da', '67a4b963-907f-521a-78f2-85287a094283', '[]', '[]', '{}', now(), now(), 'blueprint', '67a4b963-907f-521a-78f2-85287a094283', '67a4b963-907f-521a-78f2-85287a094283', TRUE, 8, 14, 45, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('67a4b963-907f-521a-78f2-85287a094283', 'Mikrocomputer med adgangskode', NULL, 'Physical', NULL, '[]', $j$[{"id":"program","section":"setup","type":"text","config":{"text":"Skriv et program, der viser adgangskoden, når børnene udfører handlingen. Test det, og tjek batterierne eller strømforsyningen."}},{"id":"place","section":"setup","type":"text","config":{"text":"Lav en kort vejledning, så børnene ved, hvad de skal gøre med den, uden at den røber adgangskoden. Gem mikrocomputeren på stedet."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene finder den, udfører handlingen og skriver adgangskoden i appen. Hjælp i trin: 1) fortæl, at den reagerer på noget, 2) vis handlingen, 3) sig adgangskoden."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Start programmet forfra, og skift batterier, hvis de er svage."}}]$j$::jsonb, '1c1e845e-fb1f-ca5b-145e-17de01173119')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '1c1e845e-fb1f-ca5b-145e-17de01173119'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('microcomputer', 'Material', 1, FALSE), ('usb-stick', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '1c1e845e-fb1f-ca5b-145e-17de01173119'::uuid);

-- microcomputer-password (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('1669e74d-975c-3c3e-0eb0-3abea07f6ce4', :'owner'::uuid, 'Micro-computer password', 'A micro-computer that shows a password when the children do something specific, such as shaking it or pressing a button.', 'en', 'f9ed3282-e8d1-a464-f5ec-869d33b126ca', '[]', '[]', '{}', now(), now(), 'blueprint', 'f9ed3282-e8d1-a464-f5ec-869d33b126ca', 'f9ed3282-e8d1-a464-f5ec-869d33b126ca', TRUE, 8, 14, 45, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('f9ed3282-e8d1-a464-f5ec-869d33b126ca', 'Micro-computer password', NULL, 'Physical', NULL, '[]', $j$[{"id":"program","section":"setup","type":"text","config":{"text":"Write a program that shows the password when the children do the action. Test it and check the batteries or the power supply."}},{"id":"place","section":"setup","type":"text","config":{"text":"Make a short instruction so the children know what to do with it, without giving away the password. Hide the micro-computer at the place."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children find it, do the action and enter the password in the app. Help in steps: 1) tell them it reacts to something, 2) show the action, 3) tell them the password."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Restart the program and change the batteries if they are weak."}}]$j$::jsonb, '1669e74d-975c-3c3e-0eb0-3abea07f6ce4')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '1669e74d-975c-3c3e-0eb0-3abea07f6ce4'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('microcomputer', 'Material', 1, FALSE), ('usb-stick', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '1669e74d-975c-3c3e-0eb0-3abea07f6ce4'::uuid);

-- padlocked-box (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('9de0d3d4-5a12-e1e0-dba5-5188f3c0c6a4', :'owner'::uuid, 'Aflåst kasse', 'En kasse med en kodelås. Koden fra et tidligere trin åbner den.', 'da', '9f0593f6-c1ea-20b7-c60d-e385ec2bf5bc', '[]', '[]', '{}', now(), now(), 'blueprint', '9f0593f6-c1ea-20b7-c60d-e385ec2bf5bc', '9f0593f6-c1ea-20b7-c60d-e385ec2bf5bc', TRUE, 5, 14, 10, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('9f0593f6-c1ea-20b7-c60d-e385ec2bf5bc', 'Aflåst kasse', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Læg skatten eller næste ledetråd i kassen. Sæt låsen på, og stil koden. Skriv koden ned et sted, du kan finde den igen."}},{"id":"place","section":"setup","type":"text","config":{"text":"Skjul kassen på stedet. Læg den ikke så højt, at børnene ikke kan nå den."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene finder kassen og skal skrive koden ind i appen. Koden fås fra det forrige trin. Hvis de går i stå: 1) mind dem om, hvor koden kom fra, 2) sig, hvor mange cifre den har, 3) giv dem koden."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Læg skatten tilbage, luk kassen og stil låsen på 000, eller på den kode du har valgt."}}]$j$::jsonb, '9de0d3d4-5a12-e1e0-dba5-5188f3c0c6a4')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '9de0d3d4-5a12-e1e0-dba5-5188f3c0c6a4'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('small-box', 'Material', 1, FALSE), ('padlock-3-digit', 'Material', 1, FALSE), ('paper', 'Material', 1, TRUE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '9de0d3d4-5a12-e1e0-dba5-5188f3c0c6a4'::uuid);

-- padlocked-box (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('dbbd6781-c6d2-cb53-28da-3288b3e3396b', :'owner'::uuid, 'Padlocked box', 'A box with a combination lock. The code from an earlier step opens it.', 'en', 'beef40fd-0e4d-3972-4a73-da6de68b96d9', '[]', '[]', '{}', now(), now(), 'blueprint', 'beef40fd-0e4d-3972-4a73-da6de68b96d9', 'beef40fd-0e4d-3972-4a73-da6de68b96d9', TRUE, 5, 14, 10, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('beef40fd-0e4d-3972-4a73-da6de68b96d9', 'Padlocked box', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Put the treasure or the next clue in the box. Fit the lock and set the code. Write the code down somewhere you can find it again."}},{"id":"place","section":"setup","type":"text","config":{"text":"Hide the box at the place. Do not put it so high that the children cannot reach it."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children find the box and enter the code in the app. The code comes from the previous step. If they are stuck: 1) remind them where the code came from, 2) tell them how many digits it has, 3) give them the code."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put the treasure back, close the box and set the lock to 000, or to the code you chose."}}]$j$::jsonb, 'dbbd6781-c6d2-cb53-28da-3288b3e3396b')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), 'dbbd6781-c6d2-cb53-28da-3288b3e3396b'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('small-box', 'Material', 1, FALSE), ('padlock-3-digit', 'Material', 1, FALSE), ('paper', 'Material', 1, TRUE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = 'dbbd6781-c6d2-cb53-28da-3288b3e3396b'::uuid);

-- printed-cipher-table (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('a1347769-a91b-4366-a9e6-cd9fd09e2628', :'owner'::uuid, 'Kodetabel på papir', 'En trykt tabel med alfabetet og en kode, som børnene bruger til at tyde en besked.', 'da', '18af7e5d-fcfc-b4fa-d572-e9a660b76fda', '[]', '[]', '{}', now(), now(), 'blueprint', '18af7e5d-fcfc-b4fa-d572-e9a660b76fda', '18af7e5d-fcfc-b4fa-d572-e9a660b76fda', TRUE, 7, 14, 20, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('18af7e5d-fcfc-b4fa-d572-e9a660b76fda', 'Kodetabel på papir', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print tabellen med det danske alfabet (æ, ø og å er med) og den kodede besked. Tjek, at tabellen dækker alle bogstaverne i beskeden, også w, hvis den bruger det."}},{"id":"place","section":"setup","type":"text","config":{"text":"Lad tabellen ligge sammen med beskeden, eller gem dem hver for sig, hvis det er en del af opgaven."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene tyder beskeden og skriver ordet i appen. Hjælp i trin: 1) forklar, hvordan tabellen læses, 2) tyd det første bogstav sammen med dem, 3) sig ordet."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Saml arkene, og print nye, hvis der er skrevet på dem."}}]$j$::jsonb, 'a1347769-a91b-4366-a9e6-cd9fd09e2628')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), 'a1347769-a91b-4366-a9e6-cd9fd09e2628'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('paper', 'Material', 2, FALSE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = 'a1347769-a91b-4366-a9e6-cd9fd09e2628'::uuid);

-- printed-cipher-table (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('df9905ec-45b7-296a-09cd-1abb3c23eba1', :'owner'::uuid, 'Printed cipher table', 'A printed table with the alphabet and a code that the children use to decode a message.', 'en', '0cba7c4f-7e8c-cba0-4b1b-14e621492caa', '[]', '[]', '{}', now(), now(), 'blueprint', '0cba7c4f-7e8c-cba0-4b1b-14e621492caa', '0cba7c4f-7e8c-cba0-4b1b-14e621492caa', TRUE, 7, 14, 20, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('0cba7c4f-7e8c-cba0-4b1b-14e621492caa', 'Printed cipher table', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print the table with the Danish alphabet (æ, ø and å included) and the coded message. Check that the table covers every letter in the message, w too if it uses one."}},{"id":"place","section":"setup","type":"text","config":{"text":"Leave the table with the message, or hide them separately if that is part of the task."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children decode the message and enter the word in the app. Help in steps: 1) explain how the table is read, 2) decode the first letter with them, 3) tell them the word."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Collect the sheets and print new ones if they have been written on."}}]$j$::jsonb, 'df9905ec-45b7-296a-09cd-1abb3c23eba1')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), 'df9905ec-45b7-296a-09cd-1abb3c23eba1'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('paper', 'Material', 2, FALSE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = 'df9905ec-45b7-296a-09cd-1abb3c23eba1'::uuid);

-- qr-jigsaw (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('74baca0e-3f78-b8b0-eea7-b5d4e1fd82f6', :'owner'::uuid, 'QR-puslespil', 'En QR-kode skåret i brikker, der er gemt forskellige steder. Børnene samler dem og scanner koden.', 'da', '92ddd39b-181c-bd1b-41a4-41e48a548525', '[]', '[]', '{}', now(), now(), 'blueprint', '92ddd39b-181c-bd1b-41a4-41e48a548525', '92ddd39b-181c-bd1b-41a4-41e48a548525', TRUE, 6, 14, 30, TRUE, 'fragment')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('92ddd39b-181c-bd1b-41a4-41e48a548525', 'QR-puslespil', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print brikkearket på karton og klip brikkerne ud langs linjerne. Saml dem selv og test, at koden kan scannes. Der er altid en kode, der kan skrives ind, hvis scanningen driller."}},{"id":"place","section":"setup","type":"text","config":{"text":"Gem en brik pr. sted. Noter, hvilken brik der ligger hvor, så du kan finde dem igen."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene samler brikkerne efterhånden og scanner den samlede kode. Hjælp i trin: 1) fortæl, hvor mange brikker der er, 2) sig, hvor næste brik ligger, 3) giv dem den skrevne kode."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Læg alle brikker tilbage hver for sig. Tæl dem, og tjek, at ingen mangler."}}]$j$::jsonb, '74baca0e-3f78-b8b0-eea7-b5d4e1fd82f6')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '74baca0e-3f78-b8b0-eea7-b5d4e1fd82f6'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('card-stock', 'Material', 1, FALSE), ('envelope', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('smartphone', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '74baca0e-3f78-b8b0-eea7-b5d4e1fd82f6'::uuid);

-- qr-jigsaw (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('d6907dc7-b638-6b04-c8e9-2112cb562c58', :'owner'::uuid, 'QR jigsaw', 'A QR code cut into pieces hidden in different places. The children assemble them and scan the code.', 'en', '8bf9c365-7179-bd99-6427-5a704e554a1c', '[]', '[]', '{}', now(), now(), 'blueprint', '8bf9c365-7179-bd99-6427-5a704e554a1c', '8bf9c365-7179-bd99-6427-5a704e554a1c', TRUE, 6, 14, 30, TRUE, 'fragment')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('8bf9c365-7179-bd99-6427-5a704e554a1c', 'QR jigsaw', NULL, 'Physical', NULL, '[]', $j$[{"id":"print","section":"setup","type":"text","config":{"text":"Print the piece sheet on card stock and cut the pieces along the lines. Assemble them yourself and test that the code scans. There is always a typed code in case scanning fails."}},{"id":"place","section":"setup","type":"text","config":{"text":"Hide one piece per place. Note which piece is where so you can find them again."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children collect the pieces along the way and scan the assembled code. Help in steps: 1) tell them how many pieces there are, 2) tell them where the next piece is, 3) give them the typed code."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put every piece back separately. Count them and check none is missing."}}]$j$::jsonb, 'd6907dc7-b638-6b04-c8e9-2112cb562c58')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), 'd6907dc7-b638-6b04-c8e9-2112cb562c58'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('card-stock', 'Material', 1, FALSE), ('envelope', 'Material', 1, TRUE), ('printer', 'Tool', 1, FALSE), ('scissors', 'Tool', 1, FALSE), ('smartphone', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = 'd6907dc7-b638-6b04-c8e9-2112cb562c58'::uuid);

-- shadow-letters (da)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('1240dbc1-48e8-e7d9-86cb-ad6caab95f1b', :'owner'::uuid, 'Skyggebogstaver', 'Lego-figurer kaster skygger, der danner bogstaver. Bogstaverne er et ord.', 'da', '268eac39-b7bd-0de3-f946-d7160f535ee5', '[]', '[]', '{}', now(), now(), 'blueprint', '268eac39-b7bd-0de3-f946-d7160f535ee5', '268eac39-b7bd-0de3-f946-d7160f535ee5', TRUE, 6, 12, 90, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('268eac39-b7bd-0de3-f946-d7160f535ee5', 'Skyggebogstaver', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Byg en figur pr. bogstav, hvis skygge ligner bogstavet, når lommelygten lyser fra siden. Prøv hver figur af på papir med bogstavet printet bag den."}},{"id":"place","section":"setup","type":"text","config":{"text":"Stil figurerne på rad i rækkefølge. Sæt lommelygten fast, så den ikke flytter sig. Skriv ordet på et ark til dig selv."}},{"id":"run","section":"runbook","type":"text","config":{"text":"Børnene aflæser skyggerne og skriver ordet i appen. Hjælp i trin: 1) fortæl, at skyggerne er bogstaver, 2) peg på det første bogstav, 3) sig ordet."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Stil figurerne på plads igen og ret lommelygten til. Tjek skyggerne i samme lys, som børnene får."}}]$j$::jsonb, '1240dbc1-48e8-e7d9-86cb-ad6caab95f1b')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '1240dbc1-48e8-e7d9-86cb-ad6caab95f1b'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('lego-bricks', 'Material', 1, FALSE), ('torch', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '1240dbc1-48e8-e7d9-86cb-ad6caab95f1b'::uuid);

-- shadow-letters (en)
INSERT INTO plans ("Id", "OwnerId", "Title", "Description", "Language", "StartSceneId", "CharactersJson", "ItemsJson", "RulesJson", "CreatedAt", "UpdatedAt", "Kind", "EntrySceneId", "ExitSceneId", "IsPublic", "AgeMin", "AgeMax", "PrepMinutes", "Reusable", "Yields")
VALUES ('936fc8e0-250d-9553-3c67-de034327d49b', :'owner'::uuid, 'Shadow letters', 'Lego figures cast shadows that form letters. The letters spell a word.', 'en', '68f609b2-89d0-ff09-a8b9-1938e3f76da8', '[]', '[]', '{}', now(), now(), 'blueprint', '68f609b2-89d0-ff09-a8b9-1938e3f76da8', '68f609b2-89d0-ff09-a8b9-1938e3f76da8', TRUE, 6, 12, 90, TRUE, 'code-word')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO scenes ("Id", "Title", "Description", "Medium", "Place", "BlocksJson", "SetupBlocksJson", "PlanId")
VALUES ('68f609b2-89d0-ff09-a8b9-1938e3f76da8', 'Shadow letters', NULL, 'Physical', NULL, '[]', $j$[{"id":"build","section":"setup","type":"text","config":{"text":"Build one figure per letter whose shadow looks like the letter when the torch shines from the side. Try each figure out on paper with the letter printed behind it."}},{"id":"place","section":"setup","type":"text","config":{"text":"Line the figures up in order. Fix the torch so it cannot move. Write the word on a sheet for yourself."}},{"id":"run","section":"runbook","type":"text","config":{"text":"The children read the shadows and enter the word in the app. Help in steps: 1) tell them the shadows are letters, 2) point at the first letter, 3) tell them the word."}},{"id":"reset","section":"reset","type":"text","config":{"text":"Put the figures back and aim the torch. Check the shadows in the same light the children will get."}}]$j$::jsonb, '936fc8e0-250d-9553-3c67-de034327d49b')
ON CONFLICT ("Id") DO NOTHING;
INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
SELECT gen_random_uuid(), '936fc8e0-250d-9553-3c67-de034327d49b'::uuid, v.m, v.k, v.q, v.o
FROM (VALUES ('lego-bricks', 'Material', 1, FALSE), ('torch', 'Material', 1, FALSE), ('paper', 'Material', 1, FALSE), ('printer', 'Tool', 1, FALSE)) AS v(m, k, q, o)
WHERE NOT EXISTS (SELECT 1 FROM blueprint_materials WHERE "BlueprintId" = '936fc8e0-250d-9553-3c67-de034327d49b'::uuid);

COMMIT;
