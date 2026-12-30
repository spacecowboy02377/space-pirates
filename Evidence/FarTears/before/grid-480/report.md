# Static tear parity

2978 hits scored independently on two clients. Full tape: 2978 sail hits / 8748 triggers. UV grid 480, 20 named curtains.

|Client / hull|Hits|Anchor X flips|Centroid X flips|Majority flips|60% opposite|75% opposite|Panel swaps|No through cut|Zero overlap¹|IoU < .50|Median IoU|5th pct|Max shift m|Swap fails|All fails|
|:--|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
|GLB 02|913|28|37|46|4|0|1|0|1|177|0.643|0.390|4.218|6|180|
|GLB 05|700|0|0|0|0|0|3|0|3|109|0.685|0.353|4.894|3|109|
|GLB 10|576|0|0|0|0|0|0|0|0|4|0.849|0.615|1.048|0|4|
|GLB 24|789|39|41|39|6|0|0|0|0|64|0.678|0.458|1.297|6|66|
|GLB all|2978|67|78|85|10|0|4|0|4|354|0.700|0.418|4.894|15|359|
|SCF 02|913|28|34|41|2|0|1|14|2|325|0.558|0.269|4.303|18|325|
|SCF 05|700|0|0|0|0|0|3|3|3|226|0.580|0.291|4.848|6|226|
|SCF 10|576|0|0|0|0|0|0|0|0|33|0.702|0.493|1.148|0|33|
|SCF 24|789|39|44|44|5|0|0|0|0|179|0.597|0.347|1.267|5|180|
|SCF all|2978|67|78|85|7|0|4|17|5|763|0.607|0.326|4.848|29|764|

¹ Both cuts exist; no common removed area at registered addresses. Counts overlap. See Tests/FarTears/README.md for gate and methods.

## Witnesses

|Case|Client|Near → far|Port area near → far|Shift m|IoU|
|:--|:--|:--|--:|--:|--:|
|`05-02-5-67`|glb|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|3.97|0.000|
|`05-05-5-13`|glb|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|4.68|0.000|
|`05-10-5-56`|glb|Curtain_Jib → Curtain_Razor|0.0% → 0.0%|4.89|0.000|
|`02-07-6-58`|glb|Curtain_Topsail → Curtain_Moonwake|0.0% → 1.1%|3.72|0.004|
|`24-04-6-55`|glb|Curtain_PixelSkull → Curtain_PixelSkull|24.2% → 63.8%|1.03|0.405|
|`24-00-6-43`|glb|Curtain_PixelSkull → Curtain_PixelSkull|36.6% → 74.5%|0.77|0.405|
|`02-07-6-58`|scf|Curtain_Topsail → Curtain_Moonwake|0.0% → 1.0%|3.65|0.000|
|`05-02-5-67`|scf|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|3.94|0.000|
|`05-05-5-13`|scf|Curtain_Razor → Curtain_Jib|0.0% → 0.0%|4.56|0.000|
|`05-10-5-56`|scf|Curtain_Jib → Curtain_Razor|0.0% → 0.0%|4.85|0.000|
|`24-00-6-43`|scf|Curtain_PixelSkull → Curtain_PixelSkull|35.9% → 79.1%|0.72|0.264|
|`02-05-5-44`|scf|Curtain_Moonwake → Curtain_Moonwake|32.6% → 68.1%|0.98|0.398|

[All comparisons](coverage.csv) · [Paired inputs and witnesses](repro.json) · [Registration](curtains.csv) · [All fire commands and breaches](../hits.json) · [Input SHA-256](../sha256.json)
