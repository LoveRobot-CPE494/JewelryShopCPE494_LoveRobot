# Gem grading and pricing: diamonds and colored gemstones

## Question

How are diamonds and colored gemstones categorized and graded, what are the criteria, and how are they priced? This note is a reference framework. A teammate will later supply data for real stones, and those values will be checked against it. It holds **no data on specific real stones or listings**. It also checks our nine catalog Gems (`Unity/JewelryShop/Assets/Data/GemCatalog/*.asset`) against the framework.

**Evidence marks used below**

- **[R]** page or PDF fetched and read. Web pages were read through a summarising fetch tool, so short quotes are as that tool returned them.
- **[R list]** only the item's title was read, in a list page we fetched; the item itself was not opened.
- **[S]** seen only as a search snippet, or read only on a secondary (non-owner) site. Not confirmed at its owner. Where no stable URL exists, the text says "search snippet, no stable URL".
- **[C]** read in our own files.
- **[J]** our judgment.
- **[S/J]** a trade convention seen in snippets and used by us as judgment; not confirmed at any owner.

Spelling is US English, except proper names (for example the Laboratory Manual Harmonisation Committee) and direct quotes.

"Today" is 2026-12-04. Every price-related source carries its publication date.

## Short answer

1. **Diamonds have one owner scale: GIA's 4Cs.** Color D-Z (five groups), clarity FL-I3 (11 grades at 10x), cut Excellent-Poor (only for standard round brilliants, D-Z), carat (0.2 g, reported to 0.01 ct). Polish, symmetry and fluorescence are extra report items.
2. **Colored gemstones have no equivalent universal scale.** Color (hue, tone, saturation) drives most of the value. There is no universal cut grade. GIA does not put a D-Z or FL-I3 grade on a colored stone. The "Type I/II/III" clarity scheme for colored stones is widely attributed to GIA, but we found it only on secondary sites [S] (Finding 5.3).
3. **Lab-grown diamonds are now a separate product with separate wording.** The FTC requires a qualifier such as "laboratory-grown". Since 1 October 2025 GIA gives them only "Premium" or "Standard", with no D-Z or clarity grade.
4. **Treatments must be disclosed** under the FTC rule stated in Finding 6. Heat on corundum, oil on emerald, irradiation on blue topaz and heat on citrine are routine. Glass filling and beryllium diffusion are the big price cutters.
5. **Diamond price is quoted per carat** on a grid of shape × weight bracket × color × clarity. The trade benchmark is the Rapaport list (asking prices, in hundreds of USD per carat). Deals happen at a "discount to Rap". Price per carat jumps at "magic sizes" such as 1.00 ct, because larger stones are rarer.
6. **Lab-grown diamonds cost a small fraction of natural ones, and the gap is widening.** De Beers reports lab-grown wholesale prices down 93% since 2020, to about USD 100/ct (2026). In 2024 its own lab-grown brand said a 2 ct lab-grown stone retailed for about 10% of a natural one.
7. **Colored stone price spans orders of magnitude between species.** GIA says even fine amethyst and citrine have "a modest price tag". Fine ruby, sapphire and emerald rise steeply per carat with size. There is no Rapaport-style public grid. The GemGuide (subscription) is the closest equivalent.
8. **Our catalog:** the Diamond's fields fit GIA. The eight colored Gems use "VVS"/"VS", which are diamond-style words with no recognised colored-stone meaning on their own. Prices for topaz, citrine, amethyst and the pink and yellow sapphires look plausible [J]. The Ruby ("Mogok, vivid red") and the Emerald ("Colombia, vivid, eye-clean") look far too cheap for those descriptions, unless they are heated or commercial grade [J].

## Findings

### 1. Diamonds: the 4Cs as defined by GIA

#### 1.1 Color (D-Z)

- The scale runs "from D for colorless to Z for light yellow, light brown, or light gray". GIA introduced it in 1953 and began at D to avoid confusion with older systems ([GIA 4Cs: Color](https://4cs.gia.edu/en-us/diamond-color/) [R]).
- Groups ([GIA blog: diamond color](https://4cs.gia.edu/en-us/blog/a-guide-to-diamond-color-d-to-z/) [S]; the same five groups appear on the GIA report's color scale, [How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]):

| Grades | Group | Meaning |
|---|---|---|
| D, E, F | Colorless | rarest, most valuable |
| G, H, I, J | Near colorless | color usually seen only by trained graders |
| K, L, M | Faint | still hard to see for an untrained eye |
| N-R | Very light | subtle color seen in larger stones |
| S-Z | Light | light yellow, brown or gray |

- **How it is graded:** under controlled lighting, the stone is compared with masterstones of known grade ([GIA 4Cs: Color](https://4cs.gia.edu/en-us/diamond-color/) [R]; [GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]). It is viewed **table down** (face down). Each masterstone sits at the top of its grade range, and there is no D master: a D has less color than the E master ([GIA PDF: Color grading D-to-Z diamonds](https://gia.edu/doc/Coloring-Grading-D-to-Z-Diamonds-at-the-GIA-Laboratory.pdf) [S]).
- A `*` beside the color grade on a GIA report means a color treatment was detected ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]).
- **Fancy color diamonds** use a separate system. They are yellow or brown diamonds with more color than the Z masterstone, or any other color ([GIA 4Cs: Color](https://4cs.gia.edu/en-us/diamond-color/) [R]). They are judged face up on the strongest area of color ([GIA fancy color factors](https://www.gia.edu/fancy-color-diamond-quality-factor) [R]). The color is described by hue, tone and saturation. The fancy grade (Faint, Very Light, Light, Fancy Light, Fancy, Fancy Intense, Fancy Vivid, Fancy Deep, Fancy Dark) is the combined effect of tone and saturation, and its boundaries shift by hue. A rare blue gets a given "Fancy" grade at a lower saturation than a yellow ([GIA PDF: Color grading of colored diamonds](https://www.gia.edu/doc/Color-Grading-of-Colored-Diamonds-in-the-GIA-Gem-Trade-Laboratory.pdf) [S]; [GIA FAQ](https://www.gia.edu/gia-faq-colored-diamond-grading-system-differ-d-to-z-diamond-grading-system) [S]). The rarest colors are pinks, blues and greens: "In diamonds, rarity equals value" ([GIA fancy color factors](https://www.gia.edu/fancy-color-diamond-quality-factor) [R]).

#### 1.2 Clarity (FL-I3)

GIA defines 11 grades, judged by a skilled grader at 10x ([GIA 4Cs: Clarity](https://4cs.gia.edu/en-us/diamond-clarity/) [R]; [GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]):

| Grade | At 10x |
|---|---|
| FL (Flawless) | no inclusions and no blemishes visible |
| IF (Internally Flawless) | no inclusions visible, only blemishes |
| VVS1, VVS2 | inclusions so slight they are difficult for a skilled grader to see |
| VS1, VS2 | inclusions seen with effort, considered minor |
| SI1, SI2 | inclusions noticeable |
| I1, I2, I3 | inclusions obvious; may affect transparency, brilliance and durability |

- **Inclusion vs blemish:** inclusions are internal or surface-reaching features formed during growth (for example, trapped crystals). Blemishes are on the surface only (scratches, nicks) ([GIA 4Cs: Clarity](https://4cs.gia.edu/en-us/diamond-clarity/) [R]; [GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]). Common plot symbols include crystal, cloud, feather and natural ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]).
- **Five factors:** size, number, position, nature, and color or relief. An inclusion directly under the table weighs more than the same one near the girdle ([GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]).

#### 1.3 Cut, proportions, polish, symmetry, fluorescence

- **Cut grade:** Excellent, Very Good, Good, Fair, Poor. It is given only to **standard round brilliants in the D-Z range** (and FL-I3) ([GIA 4Cs: Cut](https://4cs.gia.edu/en-us/diamond-cut/) [R]; [How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]). Fancy shapes get no GIA cut grade because they have no standard facet arrangement.
- **What goes into it:** face-up appearance (brightness, fire, scintillation), design (weight ratio: weight relative to diameter; durability: risk inherent in the proportions) and craftsmanship (polish, symmetry) ([GIA 4Cs: Cut](https://4cs.gia.edu/en-us/diamond-cut/) [R]).
- **Proportions terms:** crown, girdle, pavilion; table (the large top facet); culet (a tiny bottom facet, may be "none"); a round brilliant has 57 or 58 facets ([GIA 4Cs: Cut](https://4cs.gia.edu/en-us/diamond-cut/) [R]). The report's proportion diagram gives table %, total depth %, crown angle, pavilion angle, crown height %, pavilion depth %, star and lower-half lengths, girdle thickness (for example "medium to slightly thick, faceted") and culet ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R], read from the sample diagram).
- **Shape vs cut:** shape is the outline (round, princess, oval, emerald, cushion, pear, marquise, radiant, Asscher, heart). Cut is the design: facet arrangement, proportions and light behavior. Non-round shapes are "fancy cuts" ([GIA 4Cs: Cut](https://4cs.gia.edu/en-us/diamond-cut/) [R]; [GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]).
- **Polish** (surface smoothness) and **symmetry** (outline, facet shape, placement and alignment): each Excellent to Poor ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]).
- **Fluorescence:** strength and color under long-wave UV, for identification, not a 4C. "None" covers Indiscernible to Very Faint ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]). Report terms: None, Faint, Medium, Strong, Very Strong. Its color is noted at Medium or stronger ([GIA blog: fluorescence](https://4cs.gia.edu/en-us/blog/understanding-diamond-fluorescence/) [S]). About 35% of gem diamonds fluoresce, mostly blue. Strong blue can make a light yellow stone look whiter; very strong can make it look "oily" and lower its value ([GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]). A haze shows in fewer than 0.2% of fluorescent diamonds submitted to GIA ([GIA blog: fluorescence myths](https://4cs.gia.edu/en-us/blog/fact-checking-diamond-fluorescence-myths-dispelled/) [S]; [G&G Summer 2021, Luo et al.](https://www.gia.edu/gems-gemology/summer-2021-measurement-and-characterization-of-the-effects-of-blue-fluorescence-on-diamond-appearance) [S]).

#### 1.4 Carat

- 1 metric carat = 200 mg = 0.2 g. 100 points per carat: 0.25 ct is a "twenty-five pointer" ([GIA 4Cs: Carat](https://4cs.gia.edu/en-us/diamond-carat-weight/) [R]).
- Weighed to 0.001 ct and "rounded to the nearest hundredth, or point" ([GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]). The report gives the weight "to the nearest hundredth of a carat" ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]).
- **Magic sizes:** 1.00, 1.50 and 2.00 ct are sought after. A 0.99 ct stone looks the same as a 1.00 ct one, but "the price difference can be significant" ([GIA 4Cs: Carat](https://4cs.gia.edu/en-us/diamond-carat-weight/) [R]). GIA mentions a premium of up to 20% for a stone just over a magic size ([GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]).
- FTC: a diamond must be fashioned with at least 17 polished facets to be called a "diamond" without a qualifier. Weight and total-weight claims fall under 16 CFR 23.18 ([16 CFR 23.12](https://www.law.cornell.edu/cfr/text/16/23.12) [R]; [Part 23 index](https://www.law.cornell.edu/cfr/text/16/part-23) [R]).

### 2. Diamonds: other categories

#### 2.1 Natural vs laboratory-grown

- **FTC:** a "diamond" is essentially pure carbon crystallised in the isometric system, hardness 10, SG about 3.52, RI 2.42 ([16 CFR 23.12](https://www.law.cornell.edu/cfr/text/16/23.12) [R]). A lab-made stone with the same properties may be called a diamond or "cultured" only with a clear qualifier: "laboratory-created", "laboratory-grown", "[manufacturer name]-created" or similar ([16 CFR 23.12(c)(3)](https://www.law.cornell.edu/cfr/text/16/23.12) [R]; [16 CFR 23.25](https://www.law.cornell.edu/cfr/text/16/23.25) [R]). "Faux" is not enough. "Real", "genuine", "natural", "precious" and "semi-precious" may not describe a manufactured product ([16 CFR 23.27](https://www.law.cornell.edu/cfr/text/16/23.27) [R]).
- **GIA:** since 1 October 2025, lab-grown diamonds get a printed "Laboratory-Grown Diamond Quality Assessment" with **Premium** or **Standard** only. No D-Z, no clarity grade. Premium means D color, VVS or better, Excellent polish and symmetry, and Excellent cut for rounds. Standard means E-J color, VS, and Very Good. Stones below Standard get no assessment. The girdle is inscribed "Laboratory-Grown" plus the number ([GIA press release, 26 Aug 2025](https://www.gia.edu/gia-news-press/updated-laboratory-grown-diamond-services-to-launch-october-1) [R]). Before that, GIA's Laboratory-Grown Diamond Report (from 13 Oct 2020) described color and clarity "on the same scale as GIA grading reports for natural diamonds" ([GIA press release, 13 Oct 2020](https://www.gia.edu/gia-news-press/lgdr) [R]). So a lab-grown stone may carry either kind of GIA document, depending on its date.
- **CIBJO**, the international jewelry confederation, reserves "natural", "real", "precious" and "genuine" for natural materials. Its Gemstone Commission has moved to drop "laboratory grown/created" from accepted synthetic terms ([CIBJO Special Report 2026](https://cibjo.org/congress-2026/sr-coloured-stones/) [S]). In 2025, AGTA, a US gem trade association, began requiring its members to call lab-grown gems "synthetic" ([National Jeweler](https://nationaljeweler.com/articles/15262-agta-now-requiring-members-to-call-lab-grown-gems-synthetic) [S]). Bodies differ on wording; FTC wording governs US sales.

#### 2.2 Treatments

From [GIA: gem treatment](https://www.gia.edu/gem-treatment) [R]:

| Treatment | What it does | Frequency (GIA) | Stability |
|---|---|---|---|
| HPHT | removes brown, or makes other colors | "occasionally" in colorless | stable, permanent; needs a lab to detect |
| Laser drilling | channel to a dark inclusion, then bleached | "sometimes" | permanent; holes are microscopic |
| Fracture filling | high-lead glass hides fractures | "often encountered" | not stable under heat; seen with a loupe |

- GIA lists "clarity enhanced" (drilling or filling) and HPHT as treatments that should always be disclosed ([GIA blog: engagement ring terms](https://4cs.gia.edu/en-us/blog/guide-diamond-engagement-ring-terms/) [S]). Laser drilling, if detected, appears in the report Comments ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]).
- **FTC:** diamond treatments are disclosed as for any gemstone ([16 CFR 23.14](https://www.law.cornell.edu/cfr/text/16/23.14) [R]); the rule is in Finding 6.

#### 2.3 Diamond types (brief)

Type Ia: nitrogen in clusters, about 95% of natural diamonds, near colorless to pale yellow. Ib: isolated nitrogen, "extremely rare", bright "canary" yellow. IIa: no measurable nitrogen or boron, usually colorless. IIb: boron, blue to grayish blue, conducts electricity ([GIA blog: diamond types](https://4cs.gia.edu/en-us/blog/digging-diamond-types/) [R]). Type II is about 1% of natural diamonds ([G&G Summer 2024](https://www.gia.edu/gems-gemology/summer-2024-gia-update-on-laboratory-grown-diamonds) [S]). Type matters to labs because most lab-grown and HPHT-treated diamonds are type II [J].

#### 2.4 Grading reports

GIA natural diamond reports ([GIA diamond grading services](https://www.gia.edu/gem-lab-service/diamond-grading) [R]):

| Report | Weight | Content |
|---|---|---|
| Diamond Grading Report | 0.15 ct and up | full 4Cs, plotted clarity diagram, proportions diagram |
| Diamond Dossier | 0.15-1.99 ct | full 4Cs, report number laser-inscribed, no plot |
| Diamond eReport | 0.15-2.99 ct | full 4Cs, face-up image, digital only |
| Diamond Focus Report | select stones under 0.40 ct | 4Cs, inscription, digital only |
| Diamond Origin Report | 0.15 ct and up, submitted as rough | 4Cs, plot, geographic origin |

All of these cover loose, natural, D-Z diamonds only. A report number can be checked in GIA's database through the QR code ([How to read a GIA report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf) [R]). Other labs exist. Rapaport notes that stones with non-GIA reports may trade at a discount to stones with GIA reports (search snippet of Rapaport's help pages, not on the [Rapaport help page](https://help.rapaport.com/en/articles/2982406-how-to-access-and-read-the-rapaport-price-list) we read [S]).

### 3. Diamonds: pricing

- **Price per carat rises with size.** Of two diamonds equal in color, clarity and cut, the larger is rarer and its price "would likely increase accordingly" ([GIA 4Cs: Carat](https://4cs.gia.edu/en-us/diamond-carat-weight/) [R]). Total price = price per carat × carat. Price per carat itself steps up at thresholds, so total price rises faster than weight [J].
- **Thresholds:** GIA names 1.00, 1.50 and 2.00 ct as magic sizes ([GIA 4Cs: Carat](https://4cs.gia.edu/en-us/diamond-carat-weight/) [R]). The Rapaport list prices each carat-weight range in its own matrix ([Rapaport help, read 2026-12-04](https://help.rapaport.com/en/articles/2982406-how-to-access-and-read-the-rapaport-price-list) [R]). The page read did not list the brackets. The commonly quoted breaks at 0.50, 0.70, 0.90, 1.00, 1.50 and 2.00 ct are trade convention, not confirmed at Rapaport (search snippet, no stable URL) [S/J].
- **Color and clarity:** colorless stones are the rarest and "set the standard" for pricing the rest of the range ([GIA quality factors](https://www.gia.edu/diamond-quality-factor) [R]). On the grid, price falls step by step down the color rows (D to M) and across the clarity columns (IF to I3) ([Rapaport guide, 1 Mar 2007](https://rapaport.com/magazine-article/guide-to-the-rapaport-price-lists/) [R]). Exact step sizes are proprietary and not copied here.
- **Cut:** the list assumes well-cut stones ("Rapaport Spec A"). Excellent or ideal cuts sell at a premium and poor cuts at a steep discount ([Rapaport guide, 2007](https://rapaport.com/magazine-article/guide-to-the-rapaport-price-lists/) [R]). On the parcel list, Excellent cut is about +10% and Good about −10% against the Very Good base ([Rapaport help, read 2026-12-04](https://help.rapaport.com/en/articles/2982406-how-to-access-and-read-the-rapaport-price-list) [R]).
- **Fluorescence:** strong blue can lower the value of high-color stones but can raise it for J and below. Yellow or white fluorescence may call for an extra discount ([Rapaport guide, 2007](https://rapaport.com/magazine-article/guide-to-the-rapaport-price-lists/) [R]).
- **How the trade quotes prices:** the Rapaport Price List is a weekly benchmark of **high cash asking prices** for well-cut white diamonds, not transaction prices. The units are **hundreds of USD per carat**. There are Round and Pear lists (Pear also guides other fancy shapes), one matrix per weight range from 0.01 to 10.99 ct, colors D-M down the side and clarities IF-I3 across the top. It is updated on Thursdays. There is no list for fancy colored diamonds ([Rapaport help, read 2026-12-04](https://help.rapaport.com/en/articles/2982406-how-to-access-and-read-the-rapaport-price-list) [R]). Real deals happen at a **discount to the list** ("−X% Rap"). The discount depends on quality, cut, payment terms and liquidity ([Rapaport guide, 2007](https://rapaport.com/magazine-article/guide-to-the-rapaport-price-lists/) [R]).
- **Lab-grown vs natural:**
  - Lab-grown wholesale prices fell **93% since 2020**, to an average of **about USD 100/ct**. Lab-grown retail markups of around 1,000% are expected not to last. Average natural diamond jewelry spend in the US was **USD 4,063 in 2025** ([De Beers, The Diamond Report, June 2026](https://www.debeersgroup.com/news-insights/reports-and-results/the-diamond-report-edition-1) [R] for 93%, USD 100/ct and 4,063; the markup line is from the [report PDF](https://www.debeersgroup.com/~/media/Files/D/debeers-v2/documents/news-insights/reports-and-results/the-diamond-report-edition-1/De-Beers-Group-The-Diamond-Report-Final.pdf) as a search snippet [S]).
  - In May 2024, De Beers' own lab-grown brand Lightbox priced its stones at USD 500-900/ct, by color. It said a top 2 ct lab-grown stone retailed for **about 10%** of an equivalent natural diamond ([De Beers, 10 May 2024](https://www.debeersgroup.com/news-insights/business-market/2024/lightbox-lowers-its-lab-grown-diamond-retail-prices-by-more-than-a-third) [R]).
  - Earlier: lab-grown retail was about 30% of natural, wholesale about 14% ([Bain/AWDC, 7 Feb 2022](https://www.bain.com/insights/a-brilliant-recovery-shapes-up-the-global-diamond-industry-2021-to-22/) [R]: 30% retail and 14% wholesale in 2021, down from 35% and 20% in 2020). The trend is a steady widening of the gap.
- **Retail markup:** no primary source read gives a general markup for natural diamonds. The only figure found is De Beers' "~1,000%" for lab-grown retail over wholesale ([De Beers report PDF, June 2026](https://www.debeersgroup.com/~/media/Files/D/debeers-v2/documents/news-insights/reports-and-results/the-diamond-report-edition-1/De-Beers-Group-The-Diamond-Report-Final.pdf), search snippet [S]). Treat retail as list minus discount, plus a retailer margin that varies widely [J].

### 4. Colored gemstones: how they are categorized

#### 4.1 "Precious" vs "semi-precious"

Traditionally, diamond, ruby, sapphire and emerald were "precious" and the rest "semi-precious". The split is no longer a formal category:
- CIBJO tells members not to call gemstones semi-precious, "as all gemstones are precious only with some being costlier than others" ([CIBJO Diamond Book 2024](https://CIBJO.ORG/wp-content/uploads/2024/04/CIBJO-DD-Official-English-Version-2024.pdf) [S]).
- A GIA book review calls the terms outdated: red spinel or alexandrite can sell for as much as the "precious" four ([GIA book review](https://www.gia.edu/gia-news-research-smithsonian-nature-guide-gems) [S]).
- The FTC only bars both words for manufactured products ([16 CFR 23.27](https://www.law.cornell.edu/cfr/text/16/23.27) [R]).

#### 4.2 Species and variety

A **species** is the mineral; a **variety** is a trade name for a color or look within it. LMHC reports state both, for example "Species: natural corundum / Variety: padparadscha sapphire" ([LMHC Information Sheet 4, v11, May 2025](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf) [R]).

| Species | Varieties | SG | Source |
|---|---|---|---|
| Corundum (Al₂O₃) | ruby (red); sapphire (blue, and any non-red color: pink, yellow, padparadscha, "fancy sapphire") | 4.00 | [GIA sapphire](https://www.gia.edu/sapphire) [R], [GIA ruby](https://www.gia.edu/ruby) [R] |
| Beryl | emerald (bluish green to green), aquamarine, morganite, heliodor | 2.72 (emerald) | [GIA emerald](https://www.gia.edu/emerald) [R] |
| Quartz (SiO₂) | amethyst (purple), citrine (yellow-orange), ametrine | 2.66 | [GIA amethyst](https://www.gia.edu/amethyst) [R], [GIA citrine](https://www.gia.edu/citrine) [R] |
| Topaz | colorless, blue (London Blue, Swiss Blue, Sky Blue are trade names for treated blues), imperial | 3.53 | [GIA topaz](https://www.gia.edu/topaz) [R]; trade names [J] |
| Diamond (C) | D-Z and fancy colors | 3.52 | [16 CFR 23.12](https://www.law.cornell.edu/cfr/text/16/23.12) [R] |

Mohs hardness of the nine shop stones: diamond 10, corundum 9, topaz 8 ([GIA topaz](https://www.gia.edu/topaz) [R]), beryl (emerald) 7.5-8, quartz 7. The panel shows these as `Mohs 7.5–8`.

Other common gems. Each cell is from the GIA gem page linked in the first column [R] unless marked; treatments are from [GIA: gem treatment](https://www.gia.edu/gem-treatment) [R]; AGTA letters as in Finding 6.

| Gem | Species / family, SG | Typical treatments (AGTA code) | Clarity expectation | Main price drivers |
|---|---|---|---|---|
| [Spinel](https://www.gia.edu/spinel) | spinel (MgAl₂O₄), 3.60 | none listed on GIA's treatment page; "cobalt spinel" has its own LMHC sheet, IS 14 ([list](https://www.lmhc-gemmology.org/gemstones/) [R list]) | "no visible inclusions is preferred" | bright red, cobalt blue, vivid pink and orange most valued; fine color "rare above five carats" |
| [Tourmaline](https://www.gia.edu/tourmaline) | tourmaline group (elbaite, dravite, liddicoatite …), 3.06 | heat to lighten dark green (H); fracture filling less common (F); some pink/yellow colors from radiation, natural or lab (R) | pink to red "often has more visible inclusions than green to blue" (Type III for red, per [IGS](https://www.gemsociety.org/article/gia-gem-clarity-grading-codes) [S]) | color; Paraíba (copper-colored vivid blue-green) is the premium variety and has an LMHC sheet, IS 6 ([list](https://www.lmhc-gemmology.org/gemstones/) [R list]); size effect "varies with the variety" |
| [Garnet](https://www.gia.edu/garnet) | garnet group (almandine, andradite, grossular, pyrope, rhodolite, spessartine), 3.47-4.15 | rarely treated; tsavorite diffusion reported but "not been substantiated" | red garnets "often don't have eye-visible inclusions" | color: dark reds affordable, greens (tsavorite, demantoid) "rare and valuable"; demantoid's horsetail inclusions add value |
| [Tanzanite](https://www.gia.edu/tanzanite) | zoisite, 3.35 | "often heated at low temperatures" to remove brown (H); coating "rarely used" (C); LMHC sheet IS 15 ([list](https://www.lmhc-gemmology.org/gemstones/) [R list]) | eye-visible inclusions lower value, most in light stones | deep, saturated violet-blue or blue-violet; GIA links fine color to larger sizes (it mentions five carats) |
| [Peridot](https://www.gia.edu/peridot) | olivine, 3.34 | none listed on GIA's treatment page | "Most fine peridot is eye clean" | pure grass green over the common yellowish green; size |
| [Aquamarine](https://www.gia.edu/aquamarine) | beryl, 2.72 | heat to remove the green (H); filling less common (F) | most cut stones look eye-clean | "moderately strong dark blue to slightly greenish blue"; clarity; cutting matters because the color is light |
| [Opal](https://www.gia.edu/opal) | hydrated silica (not crystalline), 2.15 | not on GIA's treatment page; hydrophane opal has LMHC sheet IS 13 ([list](https://www.lmhc-gemmology.org/gemstones/) [R list]); doublets and triplets are assembled stones (ASBL) [J] | "different levels of clarity for different types" | "Play-of-color, intensity, and pattern" |
| [Turquoise](https://www.gia.edu/turquoise) | hydrated copper aluminum phosphate, 2.76 | impregnation with wax or plastic "frequently seen" (I, W); dye (D) | porous, opaque; judged by matrix, not inclusions | even blue (trade term "Persian blue"), smooth texture, little matrix |
| [Jade](https://www.gia.edu/jade) | two minerals: jadeite (3.34) and nephrite (2.95) | jadeite: acid bleaching then polymer impregnation, "frequently" (B, I); nephrite: dye (D) | judged by transparency and texture | green, best "imperial jade" (near-transparent vivid green); semi-transparent and even texture |
| [Pearl](https://www.gia.edu/pearl) | organic (nacre from mollusks), not a mineral | bleaching "frequently in pearls" (B); dyeing "frequently for colored pearls" (D) | surface blemishes, not inclusions | GIA's seven factors: size, shape, color, luster, surface, nacre, matching |

Pearl naming is in FTC 16 CFR 23.19-23.23: a cultured pearl must be called "cultured" or "cultivated" with equal conspicuousness ([16 CFR 23.20](https://www.law.cornell.edu/cfr/text/16/23.20) [R]). Pearl treatments follow the same three-condition disclosure rule as gemstones ([16 CFR 23.23](https://www.law.cornell.edu/cfr/text/16/23.23) [R]).

#### 4.3 Natural, synthetic, simulant, imitation, assembled

- **Synthetic / lab-grown:** has "essentially the same optical, physical, and chemical properties" as the natural stone named. It must carry a qualifier ("laboratory-grown", "laboratory-created", "[manufacturer]-created", "synthetic") placed immediately before the name, with equal prominence ([16 CFR 23.25](https://www.law.cornell.edu/cfr/text/16/23.25) [R]). Example: "laboratory-created ruby".
- **Imitation / simulant:** looks like a gem but does not share its properties (for example, glass sold as emerald). It must be called "imitation" or "simulated" ([16 CFR 23.25](https://www.law.cornell.edu/cfr/text/16/23.25) [R]; AGTA code IMIT, [AGTA codes via Stuller](https://www.stuller.com/agta-codes) [S]).
- **Assembled:** doublets and triplets (AGTA code ASBL) ([AGTA codes via Stuller](https://www.stuller.com/agta-codes) [S]).
- An unqualified "ruby" or "emerald" means natural ([CIBJO Diamond Book 2024](https://CIBJO.ORG/wp-content/uploads/2024/04/CIBJO-DD-Official-English-Version-2024.pdf) [S]; [16 CFR 23.25](https://www.law.cornell.edu/cfr/text/16/23.25) [R]).

### 5. Colored gemstones: grading criteria

No lab issues a universal 4Cs-style grade for colored stones. Labs identify the stone, report treatments and, on request, give an origin opinion. Quality is judged by the trade. GIA's emerald report classifies only the level of clarity enhancement (minor, moderate or significant) and does "not ... offer an overall clarity grade" ([GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]).

#### 5.1 Color (most of the value)

- Color is described by **hue** (red, blue, green and so on), **tone** (light to dark) and **saturation** (strength). GIA's colored stone grading course teaches "how to describe color by hue, tone and saturation" within "the GIA Colored Stone Grading System" ([GIA Colored Stone Grading lab class](https://www.gia.edu/gem-education/course-color-gem-grading-carlsbad) [R]). The page does not publish the scale steps.
- Ruby: color is the most important factor. The finest is "pure, vibrant red to slightly purplish red". Orange or purple overtones lower value; too dark dulls the stone; too light makes it a pink sapphire ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]).
- Emerald: "most of all, about color". Bluish green to pure green, vivid saturation, tone "not too dark" ([GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]).
- Sapphire: strong to vivid saturation is preferred in every color. Kashmir blues are "intensely saturated and velvety" and set the standard ([GIA sapphire](https://www.gia.edu/sapphire) [R]).

#### 5.2 Trade color terms and who defines them

| Term | Gem | Who defines it |
|---|---|---|
| Padparadscha | corundum | **LMHC harmonized definition**: pinkish orange to orangey pink, pastel tone, low to medium saturation, any origin, color stability test mandatory. Excluded: Be-diffused, glass-filled, irradiated or dyed stones ([LMHC IS 4, May 2025](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf) [R]) |
| Pigeon's blood | ruby | **No LMHC sheet** (not among the 16 listed, [LMHC sheets](https://www.lmhc-gemmology.org/gemstones/) [R]). Each lab defines it. GRS: "vivid red", no brown or orange, origin-independent, heated allowed, excluded for Be, lead-glass, diffusion or synthetic ([GRS, 30 Apr 2015](https://www.gemresearch.ch/news/2015/04/30/the-making-of-an-international-color-standard-by-grs-pigeons-blood-and-royal-blue) [R]). GIA calls it a historical trade term that can mislead ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]) |
| Royal blue | sapphire | No LMHC sheet; lab-specific (GRS and others) ([GRS 2015](https://www.gemresearch.ch/news/2015/04/30/the-making-of-an-international-color-standard-by-grs-pigeons-blood-and-royal-blue) [R]) |
| Cornflower blue | sapphire | No LMHC sheet found; lab or trade usage [J] |

The LMHC (Laboratory Manual Harmonisation Committee) has seven member labs: CGL, CISGEM, DSEF, GIA, GIT (Thailand), Gübelin and SSEF ([LMHC IS 4](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf) [R]). A term like "royal blue" in a catalog is only meaningful with the lab that issued it [J].

#### 5.3 Clarity

- **Clarity types (attributed to GIA):** Type I "usually eye clean" (aquamarine, morganite, heliodor, tanzanite, green tourmaline, blue zircon), Type II "usually included" (ruby, sapphire, garnet, spinel, peridot, amethyst, citrine), Type III "almost always included" (emerald, red/watermelon tourmaline). Grade words VVS, VS, SI1, SI2, I1-I3 are read *relative to the type*: VS in a Type III stone means obvious inclusions at 10x, possibly eye-visible. There is no IF grade for colored stones ([IGS: GIA gem clarity grading codes](https://www.gemsociety.org/article/gia-gem-clarity-grading-codes) [S, secondary]). **Not confirmed at gia.edu**; no GIA page read uses Type I/II/III for clarity. Treat it as trade practice from GIA's teaching, not a GIA lab report scale. IGS does not list topaz. We place blue topaz in Type I because GIA says jewelry topaz is "typically eye clean" ([GIA topaz](https://www.gia.edu/topaz) [R]) [J].
- **Eye-clean** (no inclusion visible to the unaided eye at normal distance) is the practical trade standard. Topaz in jewelry is "typically eye clean" ([GIA topaz](https://www.gia.edu/topaz) [R]). Eye-visible inclusions are uncommon in citrine ([GIA citrine](https://www.gia.edu/citrine) [R]). "Inclusion-free rubies are practically nonexistent" ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]).
- **Emerald:** inclusions visible to the unaided eye are typical and accepted. Eye-clean emeralds are rare and "especially valuable". Mossy inclusions are called **jardin** ("garden") ([GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]).
- Some inclusions add value: rutile silk softens ruby color, and fine inclusions give Kashmir sapphire its velvety look ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]; [GIA sapphire factors](https://www.gia.edu/sapphire-quality-factor) [R]).

#### 5.4 Cut

- No universal cut grade exists for colored stones [J; consistent with GIA giving cut grades to round diamonds only, [GIA 4Cs: Cut](https://4cs.gia.edu/en-us/diamond-cut/) [R]].
- Faults GIA names: a **window**, a see-through area from a shallow pavilion cut to save weight ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]). **Extinction**, dark areas in the face-up stone, is the other common fault [J]. Cutters also orient the table for the best pleochroic color (ruby, emerald) ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]; [GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]).
- The emerald cut suits emerald: it limits the effect of fractures, protects the brittle corners, and lets cutters adjust tone ([GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]).

#### 5.5 Carat, size and density

The same carat weight does not mean the same size. A denser species looks smaller at equal weight. SG: quartz 2.66, beryl 2.72, diamond 3.52, topaz 3.53, corundum 4.00 (sources in 4.2). So a 1 ct amethyst has about 1.5 times the volume of a 1 ct sapphire (4.00 / 2.66) [J, arithmetic]. Price per carat rises steeply with size for fine ruby and emerald ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]; [GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]). It does **not** rise dramatically for citrine or amethyst ([GIA citrine](https://www.gia.edu/citrine) [R]; [GIA amethyst](https://www.gia.edu/amethyst) [R]).

#### 5.6 Origin

- GIA's Identification & Origin Report gives an origin opinion for sapphire, ruby, emerald, alexandrite, Paraíba-type tourmaline and red spinel. It says "inconclusive" when it cannot decide. Confidence is high for emerald and many rubies, harder for blue sapphire ([How to read a GIA Identification and Origin Report](https://www.gia.edu/doc/How_to_Read_a_GIA_Identification_and_Origin_Report.pdf), search snippet [S]; [G&G Winter 2019: origin dilemma](https://www.gia.edu/gems-gemology/winter-2019-geographic-origin-dilemma) [S]).
- Origin moves price. An untreated intense-blue Kashmir sapphire is worth far more than a similar stone from elsewhere, though GIA notes this rests partly on perception ([GIA value factors](https://www.gia.edu/gia-news-research/value-factors-design-cut-quality-colored-gemstone-value-factors) [S]; the page timed out on fetch). Mogok (Myanmar) is "the source of many of the world's most fabulous" rubies ([GIA ruby](https://www.gia.edu/ruby) [R]). GIA also warns that "a single source never yields gems that are all the same color and quality" ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]).
- Trade color terms such as pigeon's blood are origin-independent at the labs that define them ([GRS 2015](https://www.gemresearch.ch/news/2015/04/30/the-making-of-an-international-color-standard-by-grs-pigeons-blood-and-royal-blue) [R]; [LMHC IS 4](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf) [R]).

### 6. Colored gemstones: treatments and disclosure

From [GIA: gem treatment](https://www.gia.edu/gem-treatment) [R], except where marked:

| Gem | Usual treatment | GIA notes | Effect on price |
|---|---|---|---|
| Ruby, sapphire (all colors) | **Heat** | lightens purplish tones in ruby, intensifies blue in sapphire; durable, permanent | routine; unheated stones (with a lab report) command a premium [J] |
| Corundum | **Beryllium (lattice) diffusion** | "widespread"; permanent; "extremely difficult to detect" | large discount; bars "padparadscha" and GRS "pigeon's blood" ([LMHC IS 4](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf) [R]; [GRS](https://www.gemresearch.ch/news/2015/04/30/the-making-of-an-international-color-standard-by-grs-pigeons-blood-and-royal-blue) [R]) |
| Ruby, sapphire | **Lead-glass filling** | "often encountered"; filler harmed by heat, chemicals | very large discount [J]; LMHC IS 3 covers report wording ([list](https://www.lmhc-gemmology.org/gemstones/) [R]) |
| Emerald | **Oil, wax or resin** in fissures | often; amount negligible to major; hot water can damage it | value falls as the level rises (GIA reports minor / moderate / significant) ([GIA emerald factors](https://www.gia.edu/emerald-quality-factor) [R]) |
| Blue topaz (London, Swiss, Sky) | **Irradiation, usually then heat** | "extremely frequent"; stable unless heated | the norm; strong natural blue is rare, so blue topaz is treated by default (GIA); price stays low (Finding 7) [J] |
| Citrine | **Heat** (from amethyst) | "Most citrine on the market" ([GIA citrine](https://www.gia.edu/citrine) [R]); permanent | the norm; little effect on price [J] |
| Amethyst | usually none in the GIA pages read | | |

**AGTA enhancement codes** ([AGTA codes as listed by Stuller](https://www.stuller.com/agta-codes) [S]; AGTA's own manual returned 403): N natural (no known modification); E "enhanced" in the traditional way (search snippet, no stable URL [S]); B bleaching; C coating; D dyeing; F filling (glass, plastic, borax); H heating; HP heat and pressure; I impregnation; O oiling/resin infusion; R irradiation (may be followed by heat); U diffusion; W waxing; ASBL assembled; IMIT imitation; SYN synthetic. The 17th edition added HR, heating with residue ([National Jeweler](https://nationaljeweler.com/articles/15262-agta-now-requiring-members-to-call-lab-grown-gems-synthetic) [S]).

**FTC rule (the one full statement in this note):** disclose when the treatment is not permanent, needs special care, or significantly affects value ([16 CFR 23.24](https://www.law.cornell.edu/cfr/text/16/23.24) [R]). CIBJO adds that disclosure must come before the sale closes ([CIBJO Diamond Book 2024](https://CIBJO.ORG/wp-content/uploads/2024/04/CIBJO-DD-Official-English-Version-2024.pdf) [S]).

### 7. Colored gemstones: pricing

- **Order of drivers:** color first (GIA, every species page read), then clarity (inclusions cut value "significantly" when they hurt transparency, [GIA ruby](https://www.gia.edu/ruby) [R]), then size (steep per-carat rise for fine stones), then origin and treatment status (sections 5.6, 6).
- **Spread between species is huge.**
  - GIA: "Even fine amethyst has a modest price tag", and amethyst was once priced like ruby until large Brazilian finds ([GIA amethyst](https://www.gia.edu/amethyst) [R]).
  - GIA says the same of citrine, and that large citrine stays affordable ([GIA citrine](https://www.gia.edu/citrine) [R]).
  - Colorless topaz is "plentiful" and blue topaz "widely available" ([GIA topaz](https://www.gia.edu/topaz) [R]).
  - By contrast, ruby "can command the highest prices of any colored gemstone", and fine rubies over 1 ct are "very rare" ([GIA ruby factors](https://www.gia.edu/ruby-quality-factor) [R]).
- **No public grid like Rapaport.** The GemGuide (Gemworld International, subscription) is the trade reference. It sorts each species into quality tiers (Commercial, Good, Fine, Extra-Fine) and size bands (for example "1 to under 2 cts"). It gives per-carat wholesale memo prices that retail jewelers paid, quoted per stone; cultured pearls are priced by the strand ([JCK gem pricing report, 1 Jun 2007](https://www.jckonline.com/magazine-article/gem-pricing-report-33244) [R, secondary: JCK reproducing GemGuide]). A North American bias is claimed by a retailer page ([skyjems.ca](https://skyjems.ca/pages/encyclopedia-gemguide) [S]; see also [IGS: how to use a price guide](https://www.gemsociety.org/article/how-to-use-price-guide) [S]). No GemGuide prices are copied here.
- **Illustrative numbers:** we found no authoritative, current, public per-carat ranges for retail colored stones. The only producer figures seen were Gemfields auction averages of mixed-quality *rough*, which are not comparable to cut retail stones ([Gemfields ruby auction page](https://gemfields.com/gemfields-record-ruby-auction-result-in-singapore/), undated, search snippet [S]). So the catalog checks in section 8 are judgment [J], not citations.

### 8. Our catalog against this framework

**Code [C].** `GemCatalogEntry.cs` holds `GemName`, `Key` (Cut + Color), `Carat` (float), `Clarity` (free string), `Origin` (string), `PriceBaht` (int), `ColorQuality` (colored Gems only), `ColorGrade` (Diamond only, D-Z letter), `CutGrade` (Diamond only), `ClarityExplanation`, `InclusionSeed` and `Inclusions`. `ColorGradeScale.cs` maps a D-Z letter to a 0-1 strip position and to the five GIA group names. The group boundaries match section 1.1.

**Missing fields** (for real-stone comparison): species, variety, polish, symmetry, fluorescence, table %, depth %, measurements (mm), shape (our Cut is only Round or Emerald), report lab and number, natural vs lab-grown, treatment (code), origin source (lab opinion or seller claim), clarity type (I/II/III) for colored Gems, and a price currency and date.

**Per Gem.** Values are read from `Assets/Data/GemCatalog/*.asset` [C]. USD is converted at **about 33 THB/USD** (assumed, not checked, 2026-12-04) [J]. Check the current rate before relying on it. Plausibility is a rough retail sanity check [J].

| Gem (asset) | Catalog values [C] | Scale that applies | Correct-looking clarity | Price check [J] |
|---|---|---|---|---|
| Diamond (`Clear_Round`) | 0.50 ct, F, VS1, Excellent, Botswana, ฿52,000 | GIA D-Z, FL-I3, cut grade (round, so a cut grade is valid) | "VS1" is correct | ≈ USD 1,580 (≈ USD 3,150/ct). Plausible for a natural 0.50 ct F VS1 at the lower end of retail. About 3-10× too high for lab-grown. The note should say natural. Origin is not on a standard GIA grading report (only on the Origin Report) |
| Blue Sapphire (`Blue_Round`) | 1.15 ct, "VVS", "Royal blue", Sri Lanka, ฿38,500 | corundum, Type II | "Type II, eye-clean (minor inclusions at 10x)" or "VS (Type II)"; plain "VVS" has no colored-stone meaning without the type | ≈ USD 1,170 (≈ USD 1,010/ct). Plausible for a heated, good-quality Sri Lankan blue. Low for a lab-certified "royal blue". Drop "royal blue" or name the lab |
| Ruby (`Red_Round`) | 1.02 ct, "VS", "Vivid red", Mogok, ฿45,900 | corundum, Type II | "Type II, slightly included, eye-clean" | ≈ USD 1,390 (≈ USD 1,360/ct). **Too low** for an unheated Mogok vivid red over 1 ct (GIA: fine rubies over 1 ct "very rare"). Plausible only if heated or commercial; then say "heated (H)" and soften "Vivid" |
| Pink Sapphire (`Pink_Round`) | 0.9 ct, "VS", "Vivid pink", Madagascar, ฿21,900 | corundum, Type II | "Type II, eye-clean" | ≈ USD 660 (≈ USD 740/ct). Plausible for heated |
| Yellow Sapphire (`Yellow_Emerald`) | 1.5 ct, "VS", "Canary yellow", Chanthaburi, ฿27,500 | corundum, Type II | "Type II, eye-clean" | ≈ USD 830 (≈ USD 560/ct). Plausible for heated. "Canary" is a diamond trade word (type Ib), so prefer "Vivid yellow". Chanthaburi is mainly a trading and heat-treatment center today [J], so "Origin" may be the market, not the mine |
| Emerald (`Green_Emerald`) | 1.3 ct, "Eye-clean", "Vivid green", Colombia, ฿49,000 | beryl, Type III | "Type III; moderate inclusions (jardin), clarity enhancement: minor" (GIA-style); "eye-clean" is rare and premium | ≈ USD 1,480 (≈ USD 1,140/ct). **Too low** for a vivid, eye-clean Colombian emerald (GIA: eye-clean is rare and "especially valuable"). Plausible for an oiled, visibly included commercial stone. Add the treatment (O, minor/moderate) and make clarity "slightly included" |
| London Blue Topaz (`Blue_Emerald`) | 3 ct, "VVS", "London blue", Brazil, ฿4,500 | topaz, Type I | "Type I, eye-clean" | ≈ USD 136 (≈ USD 45/ct). Plausible. Always irradiated (R): add the treatment. "VVS" → "eye-clean" |
| Citrine (`Orange_Emerald`) | 2.4 ct, "Eye-clean", "Golden orange", Brazil, ฿2,900 | quartz, Type II (per IGS) | "eye-clean" is fine | ≈ USD 88 (≈ USD 37/ct). Plausible. Almost certainly heated amethyst (H) |
| Amethyst (`Purple_Round`) | 2.1 ct, "Eye-clean", "Deep purple", Brazil, ฿3,900 | quartz, Type II (per IGS) | "eye-clean" is fine | ≈ USD 118 (≈ USD 56/ct). Plausible for fine deep purple at retail |

**Main takeaways [J]:**

- The colored Gems' "VVS"/"VS" values borrow the diamond scale. Either show "eye-clean" or "slightly included" in plain words, or show the clarity type with it ("VS, Type II").
- Add a treatment field: most of these Gems are treated as a matter of course.
- The Ruby and Emerald descriptions promise top-tier stones at mid-tier prices. Change one side or the other.

## Fill-in table template (one row per real stone)

Diamond-only fields are marked ◆. Colored-stone-only fields are marked ●.

| Field | Allowed values / scale | Notes |
|---|---|---|
| Species | corundum, beryl, quartz, topaz, diamond, spinel, … | mineral name |
| Variety | ruby, sapphire (blue/pink/yellow/padparadscha), emerald, aquamarine, amethyst, citrine, … | as on the lab report |
| Natural / lab-grown / imitation | natural; laboratory-grown (synthetic); imitation; assembled | FTC 23.25 qualifier must be shown |
| Shape | round, princess, oval, emerald, cushion, pear, marquise, radiant, Asscher, heart, … | outline |
| Cutting style | brilliant, step, mixed, cabochon | from the report |
| Carat | 0.00 ct (to 0.01) | rounded to the point |
| Measurements | min-max diameter × depth (round); L × W × D (fancy), mm | |
| ◆ Color grade | D-Z (or Fancy grade + hue for fancy colors) | group: colorless / near colorless / faint / very light / light |
| ● Color | hue, tone (light-dark), saturation (weak-vivid); optional lab trade term + lab name | e.g. "royal blue (GRS)" |
| ◆ Clarity grade | FL, IF, VVS1, VVS2, VS1, VS2, SI1, SI2, I1, I2, I3 | 10x |
| ● Clarity | type I/II/III + eye-clean / slightly / moderately / heavily included | GIA emerald report: enhancement minor/moderate/significant |
| ◆ Cut grade | Excellent, Very Good, Good, Fair, Poor | round D-Z only; else blank |
| ◆ Polish | Excellent-Poor | |
| ◆ Symmetry | Excellent-Poor | |
| ◆ Fluorescence | None, Faint, Medium, Strong, Very Strong (+ color if Medium+) | |
| ◆ Table % / Depth % | % of average diameter | |
| Treatment | AGTA code(s): N, H, HP, R, O, F, U, D, B, C, I, W, ASBL; diamonds: HPHT, laser drilled, fracture filled | "none detected" if N |
| Origin | country (mine region if known) | ● say whether it is a lab opinion or a seller claim |
| Report lab + number | GIA, … + report no. | for real-stone comparison only; our in-game Certificate (GLOSSARY) names no real laboratory. Verify online where possible |
| Report type | e.g. Diamond Grading Report / Dossier; Identification & Origin Report | |
| Price | amount + currency + date + kind (retail / wholesale / asking) | |
| Price per carat | price ÷ carat | for comparison |
| Source | where the row came from | no personal data |

## How to sanity-check a price

Each step points to the finding it rests on; the ordering and the "biggest error" ranking are our judgment [J].

1. **Identify first** (Findings 2.1, 4.3). Is it natural, lab-grown, imitation or assembled? A lab-grown diamond priced like a natural one, or the reverse, is the biggest possible error (Finding 3: about 10% of natural).
2. **Check the treatment** (Finding 6). For colored stones, heat is normal; glass filling, Be diffusion or heavy oil means a large discount. Untreated stones need a lab report to justify a premium.
3. **Work in price per carat** (Findings 3, 7) and compare stones of the same species, variety, quality tier and weight bracket.
4. **Look at weight thresholds** (Findings 1.4, 5.5). For diamonds, 0.99 vs 1.00 ct should show a clear jump. For quartz and topaz, per-carat price should barely change with size.
5. **For diamonds** (Finding 3), check color and clarity against the grid order: D-F > G-J > K-M, and IF > VVS > VS > SI > I. Higher grades should not be cheaper unless cut, fluorescence or the lab explains it.
6. **Check the words** (Findings 5.2, 5.6). "Pigeon's blood", "royal blue" or "padparadscha" need a named lab. Kashmir, Burma (Mogok) or Colombia origin needs a lab opinion before it can justify a premium.
7. **Check the lab and verify the report number** (Finding 2.4; GIA: online). Non-GIA diamond reports may trade lower.
8. **Know what kind of price it is** (Findings 3, 7). Rapaport is an asking benchmark (deals happen below it), GemGuide is wholesale, and retail adds a variable margin. Write down the date: lab-grown prices fall year on year.

## Unverified and gaps

1. **Colored-stone clarity Type I/II/III** is confirmed only on a secondary site (IGS) and in retailer snippets, not at gia.edu. GIA lab reports read here give no clarity grade to colored stones.
2. **Rapaport weight brackets** (0.50, 0.70, 0.90 …) were not listed on the Rapaport pages read. The 2007 guide is old.
3. **AGTA codes** come from Stuller's reproduction. AGTA's own manual returned 403. Code "E" is from a snippet only.
4. **Fancy color grade names**, the face-down masterstone method, the fluorescence scale wording, the diamond Type II share, GIA's origin-report scope and the CIBJO wording are search snippets only.
5. **Colored-stone price ranges:** no authoritative current public figures found. The catalog price checks are judgment, and the baht rate is an assumption.
6. **No LMHC sheet** defines pigeon's blood, royal blue or cornflower. Lab-specific definitions were only read at GRS (2015).
7. The GIA value-factors page timed out; its origin claim is a snippet.
8. **Non-catalog gems** (Finding 4.2) rest on GIA's short gem pages and treatment page. GIA lists no treatments for spinel, peridot or opal, which does not prove they are never treated.

## Sources

Web sources are linked beside each claim. Project files (read-only): `Unity/JewelryShop/Assets/Scripts/JewelryShop/Storefront/GemCatalogEntry.cs`, `Unity/JewelryShop/Assets/Scripts/JewelryShop/Core/ColorGradeScale.cs`, `Unity/JewelryShop/Assets/Data/GemCatalog/Gem_*.asset` (nine files).

Main owner sources: GIA 4Cs pages (color, clarity, cut, carat), GIA quality-factor pages (diamond, fancy color, ruby, emerald, sapphire), GIA gem pages (ruby, sapphire, emerald, topaz, citrine, amethyst, spinel, tourmaline, garnet, tanzanite, peridot, aquamarine, opal, turquoise, jade, pearl), [GIA Colored Stone Grading lab class](https://www.gia.edu/gem-education/course-color-gem-grading-carlsbad), [GIA gem treatment](https://www.gia.edu/gem-treatment), [How to read a GIA Diamond Grading Report](https://4cs.gia.edu/files/GIA-how-to-read-a-diamond-grading-report-EN.pdf), [GIA diamond grading services](https://www.gia.edu/gem-lab-service/diamond-grading), [GIA lab-grown assessment press release (26 Aug 2025)](https://www.gia.edu/gia-news-press/updated-laboratory-grown-diamond-services-to-launch-october-1), [GIA lab-grown report release (13 Oct 2020)](https://www.gia.edu/gia-news-press/lgdr); [Bain/AWDC (7 Feb 2022)](https://www.bain.com/insights/a-brilliant-recovery-shapes-up-the-global-diamond-industry-2021-to-22/); FTC Jewelry Guides 16 CFR 23.12, 23.14, 23.20, 23.23, 23.24, 23.25, 23.27 (via [Cornell LII](https://www.law.cornell.edu/cfr/text/16/part-23); eCFR blocked automated fetch); [LMHC information sheets](https://www.lmhc-gemmology.org/gemstones/) and [IS 4 (May 2025)](https://www.lmhc-gemmology.org/wp-content/uploads/2025/09/LMHC-Information-Sheet_4_V11_2025.pdf); [Rapaport help (read 2026-12-04)](https://help.rapaport.com/en/articles/2982406-how-to-access-and-read-the-rapaport-price-list) and [Rapaport guide (1 Mar 2007)](https://rapaport.com/magazine-article/guide-to-the-rapaport-price-lists/); [De Beers Diamond Report (June 2026)](https://www.debeersgroup.com/news-insights/reports-and-results/the-diamond-report-edition-1); [De Beers Lightbox release (10 May 2024)](https://www.debeersgroup.com/news-insights/business-market/2024/lightbox-lowers-its-lab-grown-diamond-retail-prices-by-more-than-a-third); [GRS (30 Apr 2015)](https://www.gemresearch.ch/news/2015/04/30/the-making-of-an-international-color-standard-by-grs-pigeons-blood-and-royal-blue). Secondary: International Gem Society, Stuller, JCK (1 Jun 2007, read), National Jeweler, skyjems.ca, CIBJO (snippet).
