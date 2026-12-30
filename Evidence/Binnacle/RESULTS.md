# Binnacle · weather-deck lighting and two full crews

The ten rail lanterns are tied to the glass fittings, not the camera. Their point lights are pooled and active on the occupied deck during deck movement, personal defence and boarding. They do not follow you below deck, illuminate a distant ship from the helm or remain on a wreck. The clients use their own photometric scales and the same positions, colour, radius and state transitions.

- `node Tests/Binnacle/deck.mjs Evidence/Umbra/frames.json Evidence/Binnacle/NightFresh Evidence/Builds/Stage-UmbraB/Flight` · `NightA`: 12 comparisons across all four designs and three quality settings. At 1280×720, 238588–310164 pixels brighter by more than 9 summed RGB units; central mean gain 5.51–6.75. [24 comparison](Rails.png) and [05 comparison](Silk.png) show matched crops, not a change of exposure. The early red runs and `GlassA`/`GlassB` retain the original failure and calibration.
- `CabinA` and `CabinControlA` retained existing cabin light behaviour. Managed lamp and full lifetime suites passed 26/26, StaticSea pole sweep 88/88 and all 20 negative controls rejected. `Tests/RenderRecovery/run.mjs` recovered twice with and without the optics checks. Native player lighting still needs visual validation.
- `--timing`: `TimeA` GPU queries in 32 paired AB/BA comparisons for 05/24: median cost difference 0.143–1.452 ms by tier and hull, A/A −0.377 to +0.060 ms. Q0 at 720p, Q1/Q2 at 1080p. Tails noisy; not an FPS guarantee. An experimental light-range branch was **not shipped**. Its first clone changed opaque tie order; even preserving original material order the Q2 gain was under 0.06 ms and the 24-deck A/A witness was unstable.

## Boarding drill

`cd Tests/Binnacle && dotnet build -c Release -o ../../Evidence/Binnacle/party -v:q && dotnet ../../Evidence/Binnacle/party/Party.dll ../../Evidence/Binnacle/Fresh.json`

One host and 23 guests, 12 versus 12, using real game sessions and in-memory transport. The initial neutral shot hit 05's stern. `Party.cs` tests legal aim on decoded copies before sending the order, without changing the live world. DayB/C/D have byte-identical data, 48 packets per run.

`node Tests/Binnacle/deck.mjs Evidence/Binnacle/DayB.json Evidence/Binnacle/CrewFresh Evidence/Builds/Stage-UmbraB/Flight --party` · `CrewA` passed 144 browser replays. The crew contrast pairs gained 7.43–10.94 on average. A projected chest inside the frustum is not proof that geometry leaves it visible. See `../Sextant/OcclusionB` for the subsequent isolated cover test. This is not a claim of 24 human players on an internet server.
