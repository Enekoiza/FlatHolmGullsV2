import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { SightingsMap } from '../components/SightingsMap';
import { PageMeta } from '../components/PageMeta';

const P = 'mb-4 text-[15px] leading-relaxed text-slate';
const H2 = 'font-serif text-[26px] font-semibold text-ink';
const H3 = 'mt-8 mb-2 font-serif text-[21px] font-semibold text-ink';
const H4 = 'mt-6 mb-2 font-serif text-[17px] font-semibold text-ink';
const H5 = 'mt-4 mb-1.5 font-serif text-[15px] font-semibold text-ink';
const YEAR = 'flex-none font-serif text-[26px] font-semibold leading-none text-eyebrow sm:text-[30px]';

const TEAM_2025 = [
  'Aurora Gonzalo Tarodo',
  'Richard Facey',
  'Mathew Facey',
  'Andy Scott',
  'Jon Middleton',
  'Cheryl Wilson',
  'Jackson Hellewell',
  'Ursula Scuderi',
  'Annabelle Booker',
  'Damián Granado Bejarano',
  'Amira Nuseibeh',
  'Megan Roberts (Flat Holm Warden)',
  'Evan Parry',
  'Simon Sinclar',
  'Tom Koszak',
];

const TEAM_ADULT_2026 = [
  'Jon Middleton',
  'Tish Russell',
  'Becky Gibbs',
  'Molly Steer',
  'Dr Aurora Gonzalo Tarodo',
  'Jackson Hellewell',
  'Katie Prescott',
  'Annabelle Booker',
  'Andrew Commins',
  'Dr Nathan Smith',
];

const TEAM_CHICK_2026 = [
  'Ryan El Assaad',
  'Dr Richard Facey',
  'Mathew Facey',
  'Dan Pryce',
  'Jack Beckett',
  'Louis Fisher',
  'Kane Brides',
  'Dr Aurora Gonzalo Tarodo',
  'Gina Jarman',
  'Grace Roberts',
  'Thomas Faulkner',
  'Chelsey Cliff',
  'Megan Roberts',
  'Charlie Welsh',
  'Amelie Sadler',
];

function CardHeading({ title, year }: { title: string; year: string }) {
  return (
    <div className="mb-3 flex flex-col gap-1 sm:flex-row sm:items-baseline sm:justify-between sm:gap-4">
      <h2 className={`${H2} min-w-0`}>
        {title}
        {!title.includes(year) && <span className="sr-only"> — {year} season</span>}
      </h2>
      <span className={YEAR} aria-hidden="true">
        {year}
      </span>
    </div>
  );
}

function TeamList({ names }: { names: string[] }) {
  return (
    <ul className="mb-4 grid grid-cols-1 gap-x-6 gap-y-1 text-[15px] text-slate sm:grid-cols-2">
      {names.map((name) => (
        <li key={name} className="flex items-center gap-2">
          <span className="h-[5px] w-[5px] flex-none rounded-full bg-teal" />
          {name}
        </li>
      ))}
    </ul>
  );
}

const REDUCED_WIDTH = 900;
const MID_WIDTH = 1400;
// Single-column figures are capped at both a container width and max-h-[540px]; a portrait photo
// hits the height cap first and paints narrower than the column, so its `sizes` slot must reflect
// that painted width — not the column width — or a retina display asks for the full original
// (2x of 750 never resolves against a 900w candidate) when the 900w copy was already enough.
const FIGURE_COLUMN_WIDTH = 750;
const FIGURE_MAX_HEIGHT = 540;

// The article's content width isn't the viewport — PublicLayout adds px-[22px] (44px) and the
// article itself adds p-6 (48px) below Tailwind's md breakpoint, md:p-8 (64px) at/above it. A
// `sizes` of plain `100vw` overstates the real slot by exactly this much, which was pushing the
// candidate selection on narrow/retina screens past the 900w tier for no reason.
const LAYOUT_PADDING = 92; // 44 (PublicLayout) + 48 (article p-6)
const LAYOUT_PADDING_MD = 108; // 44 (PublicLayout) + 64 (article md:p-8), from Tailwind's 768px breakpoint

/** Points at a pre-generated `-{width}w` copy sitting alongside the full-resolution original. */
function reducedSrc(src: string, width: number): string {
  const lastDot = src.lastIndexOf('.');
  return `${src.slice(0, lastDot)}-${width}w${src.slice(lastDot)}`;
}

/**
 * These photos render at well under REDUCED_WIDTH CSS pixels even in a single-column layout, so
 * the full-resolution original is only worth offering to displays dense enough to need it. Photos
 * whose original is already at or under REDUCED_WIDTH have no `-900w` sidecar (not worth a second
 * lossy re-encode for a few KB) — use the original directly. Originals wider than MID_WIDTH get a
 * third, intermediate candidate — without it, a 2x-DPR screen whose slot needs more than 900
 * device px jumps straight past it to the full-resolution original.
 */
function imgSizing(src: string, width?: number) {
  if (!width || width <= REDUCED_WIDTH) {
    return { src };
  }
  if (width <= MID_WIDTH) {
    return {
      src: reducedSrc(src, REDUCED_WIDTH),
      srcSet: `${reducedSrc(src, REDUCED_WIDTH)} ${REDUCED_WIDTH}w, ${src} ${width}w`,
    };
  }
  return {
    src: reducedSrc(src, REDUCED_WIDTH),
    srcSet:
      `${reducedSrc(src, REDUCED_WIDTH)} ${REDUCED_WIDTH}w, ` +
      `${reducedSrc(src, MID_WIDTH)} ${MID_WIDTH}w, ${src} ${width}w`,
  };
}

// Expresses "the slot is capped at columnWidth, but never wider than the article's actual content
// box" as plain media-condition breakpoints rather than CSS min() — min()/max()/clamp() inside a
// `sizes` attribute isn't supported before Safari 26.4 (released March 2026), and an unparseable
// entry there is dropped per spec, which silently falls back to a wildly wrong 100vw rather than
// degrading gracefully. The crossover point — the viewport width at which the padded content box
// first exceeds columnWidth — is just algebra, so a breakpoint expresses exactly the same value.
function sizesFor(columnWidth: number): string {
  const breakpointPx = columnWidth + LAYOUT_PADDING;
  if (breakpointPx < 768) {
    // The article's padding hasn't grown to md:p-8 yet by the point this figure's own cap binds,
    // so there's only one crossover to express.
    return `(min-width: ${breakpointPx}px) ${columnWidth}px, calc(100vw - ${LAYOUT_PADDING}px)`;
  }

  const breakpointMdPx = columnWidth + LAYOUT_PADDING_MD;
  return (
    `(min-width: ${breakpointMdPx}px) ${columnWidth}px, ` +
    `(min-width: 768px) calc(100vw - ${LAYOUT_PADDING_MD}px), ` +
    `calc(100vw - ${LAYOUT_PADDING}px)`
  );
}

function figureSizes(width?: number, height?: number): string {
  const columnWidth =
    width && height ? Math.round(Math.min(FIGURE_COLUMN_WIDTH, (FIGURE_MAX_HEIGHT * width) / height)) : FIGURE_COLUMN_WIDTH;
  return sizesFor(columnWidth);
}

// FigurePair's grid goes to two columns at Tailwind's sm breakpoint (640px), with a 12px gap
// between them — below that it's a single column at the full content width; at/above it, each
// column gets half of it (minus half the gap), capped at halfColumn once that's narrower. This
// can't reuse sizesFor's two-tier shape as-is: unlike Figure, the point where the halfColumn cap
// starts to bind (858px, computed below) is a *third* breakpoint layered on top of the two the
// content width's own padding change already needs.
function figurePairSizes(): string {
  const halfColumn = Math.round((FIGURE_COLUMN_WIDTH - 12) / 2);
  const cappedAtPx = halfColumn * 2 + 12 + LAYOUT_PADDING_MD; // where (100vw - LAYOUT_PADDING_MD - 12) / 2 first reaches halfColumn
  return (
    `(min-width: ${cappedAtPx}px) ${halfColumn}px, ` +
    `(min-width: 768px) calc((100vw - ${LAYOUT_PADDING_MD}px - 12px) / 2), ` +
    `(min-width: 640px) calc((100vw - ${LAYOUT_PADDING}px - 12px) / 2), ` +
    `calc(100vw - ${LAYOUT_PADDING}px)`
  );
}

function Figure({
  src,
  alt,
  caption,
  width,
  height,
}: {
  src?: string;
  alt: string;
  caption: ReactNode;
  width?: number;
  height?: number;
}) {
  const sizing = src ? imgSizing(src, width) : undefined;
  return (
    <figure className="my-6">
      {sizing ? (
        <img
          src={sizing.src}
          srcSet={sizing.srcSet}
          sizes={sizing.srcSet ? figureSizes(width, height) : undefined}
          alt={alt}
          width={width}
          height={height}
          loading="lazy"
          className="max-h-[540px] w-full rounded-xl border border-line object-contain shadow-[0_4px_16px_rgba(20,38,47,0.1)]"
        />
      ) : (
        <div className="flex aspect-[16/10] w-full items-center justify-center rounded-xl border border-dashed border-[#cbbb99] bg-cream-3 px-4 text-center text-[13px] text-sand">
          {alt}
        </div>
      )}
      <figcaption className="mt-2 text-center text-[13px] italic text-sand">{caption}</figcaption>
    </figure>
  );
}

function FigurePair({
  images,
  caption,
}: {
  images: { src: string; alt: string; width?: number; height?: number }[];
  caption: ReactNode;
}) {
  return (
    <figure className="my-6">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        {images.map((img) => {
          const sizing = imgSizing(img.src, img.width);
          return (
            <img
              key={img.src}
              src={sizing.src}
              srcSet={sizing.srcSet}
              sizes={sizing.srcSet ? figurePairSizes() : undefined}
              alt={img.alt}
              width={img.width}
              height={img.height}
              loading="lazy"
              className="max-h-[540px] w-full rounded-xl border border-line object-contain shadow-[0_4px_16px_rgba(20,38,47,0.1)]"
            />
          );
        })}
      </div>
      <figcaption className="mt-2 text-center text-[13px] italic text-sand">{caption}</figcaption>
    </figure>
  );
}

export function AboutPage() {
  return (
    <div>
      <PageMeta
        title="About the project"
        description="Learn about the Flat Holm Ringing Group in the Bristol Channel: nest counts, chick ringing, the volunteer team, and the colour-ringing project, including the 2026 field season."
        path="/about"
      />
      <div className="mb-5">
        <div className="mb-1.5 text-[12px] font-semibold uppercase tracking-[0.16em] text-eyebrow">
          The project
        </div>
        <h1 className="m-0 font-serif text-[34px] font-semibold text-ink">About</h1>
      </div>

      <article className="mx-auto mb-8 max-w-[820px] rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)] md:p-8">
        <CardHeading title="The Flat Holm Colour Ringing Project" year="2026" />

        <h3 className={H3}>Introduction</h3>

        <p className={P}>
          Flat Holm (Ynys Echni), just five miles from Cardiff Bay in the Bristol Channel, is a Local
          Nature Reserve, Site of Special Scientific Interest (SSSI) and Special Protection Area
          (SPA). Despite its small size, the island supports an extraordinary diversity of wildlife
          and is home to one of the largest breeding seabird colonies in the Bristol Channel.
        </p>

        <p className={P}>
          Among its most notable residents is the lesser black-backed gull (Larus fuscus), an
          amber-listed species under the Birds of Conservation Concern 5 (BOCC). The UK supports
          around 40% of the European breeding population, making colonies such as Flat Holm nationally
          important. The island is also home to breeding herring gulls (Larus argentatus) and a small
          number of great black-backed gulls (Larus marinus).
        </p>

        <p className={P}>
          Unfortunately, lesser black-backed gulls have undergone substantial declines since the
          1980s. Reduced breeding success at many coastal colonies has been linked to changes in food
          availability, including the closure of landfill sites and reductions in fisheries discards.
          Understanding how these changes affect breeding success and survival has never been more
          important.
        </p>

        <p className={P}>
          For more than three decades, the Flat Holm Colour Ringing Project has been helping answer
          these questions. Working alongside the island warden and a dedicated team of volunteers, the
          project monitors the colony through nest counts, adult captures and chick ringing. This
          long-term effort has built an invaluable record of individual life histories, movements and
          survival, providing insights that simply cannot be gained from short-term studies.
        </p>

        <h3 className={H3}>Flat Holm colour-ringing project</h3>

        <p className={P}>
          The Flat Holm Colour Ringing Project has been monitoring the island’s breeding gulls for
          more than 35 years. Working alongside the island warden and a dedicated team of volunteers,
          the project combines nest surveys, adult captures and chick ringing to better understand how
          the colony is changing through time.
        </p>

        <p className={P}>
          Unlike short-term studies, long-running projects allow us to follow individual birds
          throughout their lives. Every bird ringed adds another piece to the puzzle, helping us
          understand survival, breeding success, movements and how the colony responds to
          environmental change. Over the years, this continuous effort has built an invaluable record
          that would simply not exist without the commitment of generations of volunteers.
        </p>

        <Figure
          src="/about/2026/oldest-gull.webp"
          alt="Oldest known lesser black-backed gull of the Flat Holm colony"
          caption={
            <>
              The oldest known lesser black-backed gull in the Flat Holm Colony. Ringed as a chick in
              1993, it has been resighted in Quarteira, Portugal regularly over the years.
              <br />
              Photo by Thijs Horst / Oldest lesser black-backed gull of the Flat Holm gull colony
            </>
          }
          width={1600}
          height={1066}
        />

        <p className={P}>
          One remarkable example of the value of long-term monitoring is the oldest known lesser
          black-backed gull from the Flat Holm colony. Ringed as a chick in 1993, it continues to be
          recorded regularly in Quarteira, Portugal, more than three decades later. Every sighting
          helps build the story of a bird that has travelled thousands of kilometres throughout its
          lifetime.
        </p>

        <h3 className={H3}>The 2026 field season</h3>

        <p className={P}>
          Every breeding season on Flat Holm consists of three main visits to the island, each with a
          different objective. Together they allow us to monitor the size and health of the colony,
          follow individual birds throughout their lives, and build the long-term datasets needed to
          understand how the population is changing.
        </p>

        <h4 className={H4}>Nest counts</h4>

        <p className={P}>
          The first visit of the breeding season usually takes place in early to mid-May and focuses
          on counting breeding pairs across the island.
        </p>

        <p className={P}>
          For many years these surveys were carried out on foot, with volunteers searching the colony
          and marking every nest they found. This approach has provided invaluable information over
          the years, but some parts of the island are extremely difficult to access safely,
          particularly the rocky coastline where many herring gulls choose to breed.
        </p>

        <p className={P}>
          This year we continued our transition to drone surveys, funded by Cardiff Council. Flying
          above the colony allows us to survey the island with far less disturbance while also
          providing a permanent photographic record that can be analysed in detail long after the
          fieldwork has finished.
        </p>

        <Figure
          src="/about/2026/drone-controller.webp"
          alt="Volunteer holding a drone remote controller in a flowering field"
          caption="Drone remote controller"
          width={1200}
          height={1600}
        />

        <p className={P}>
          The value of this approach is quite apparent; by examining the aerial photographs, we were
          able to identify nests along the coastline that would have been extremely difficult, or
          impossible, to count from the ground. This has given us a much better understanding of the
          true size and distribution of the island’s herring gull population.
        </p>

        <Figure
          src="/about/2026/drone-yolo-detection.webp"
          alt="Drone footage of herring gull nests automatically detected using YOLO"
          caption="Drone footage of herring gull nesting on the clifftops automatically detected using YOLO (a trained algorithm)."
          width={1599}
          height={964}
        />

        <p className={P}>
          The drone images have also revealed just how well some birds hide their nests. Many are
          tucked away among rocks, dense vegetation or steep cliffs where they are almost invisible
          from ground level. Discovering nests like these helps improve the accuracy of our annual
          counts and gives us greater confidence that we are monitoring the colony as completely as
          possible.
        </p>

        <Figure
          src="/about/2026/nest-in-building.webp"
          alt="Aerial drone view with detection boxes around a gull nesting inside a roofless stone ruin"
          caption="Lesser black-backed gull nesting inside one of the old buildings"
          width={1600}
          height={1072}
        />

        <h4 className={H4}>Colour ringing project</h4>

        <p className={P}>
          Since the colour-ringing project began in 1989, a total of 5,258 gulls have been ringed on
          Flat Holm: exactly 5,000 lesser black-backed gulls and 258 herring gulls.
        </p>

        <p className={P}>
          Traditionally, the project focused mainly on young birds: chicks that were large enough to
          take a ring but not yet able to fly. The number ringed each year has varied considerably. In
          the late 1990s, the aim was around 300 chicks per year; through much of the 2000s this
          reduced to around 100 per year, before gradually increasing again to around 250–300 chicks
          per year in recent years.
        </p>

        <Figure
          src="/about/2026/chart-chicks-ringed.webp"
          alt="Number of lesser black-backed gull chicks ringed every year since 1989"
          caption="Number of lesser black-backed gull chicks ringed every year since 1989"
          width={1800}
          height={762}
        />

        <p className={P}>
          The story for adult birds is very different. Catching adults is considerably more difficult
          than catching chicks and requires a dedicated, experienced team, so the number ringed each
          year has varied much more. This year, the support from the BTO seabird ringing grant has
          allowed us to push for an additional early-season trip in May specifically targeting adults.
          The impact of this extra effort can clearly be seen in the graph below.
        </p>

        <Figure
          src="/about/2026/chart-adults-ringed.webp"
          alt="Number of lesser black-backed gull adults ringed every year since 1989"
          caption="Number of lesser black-backed gull adults ringed every year since 1989"
          width={1800}
          height={891}
        />

        <p className={P}>
          In 2026, 36 adult lesser black-backed gulls were ringed, making it the largest dedicated
          adult catch since 2016. Alongside them, the first-ever three adult herring gulls were also
          ringed on Flat Holm.
        </p>

        <h4 className={H4}>But what exactly is ringing?</h4>

        <p className={P}>
          So, what do we actually mean when we say a bird has been “ringed”?
        </p>

        <p className={P}>
          Bird ringing involves fitting a lightweight, uniquely numbered metal ring to a bird’s leg so
          that individual birds can be identified and followed through time. On Flat Holm, this work
          is carried out under the British Trust for Ornithology ringing scheme by trained and
          licensed bird ringers.
        </p>

        <p className={P}>
          For this project, however, the metal ring is only part of the story. The gulls are also
          fitted with a colour ring, carrying a unique combination of letters and numbers that can be
          read from a distance using binoculars, a telescope or even a good photograph.
        </p>

        <p className={P}>
          This means that, unlike a metal ring, which usually needs the bird to be caught again or
          found, the colour ring allows the same individual to be identified repeatedly throughout its
          life without handling it again.
        </p>

        <p className={P}>
          Every resighting adds another piece of information: where the bird has travelled, whether it
          has returned to Flat Holm, how long it has survived and, in some cases, if it is breeding
          away from Flat Holm.
        </p>

        <Figure
          src="/about/2026/adult-colour-ring.webp"
          alt="Ringer kneeling and holding an adult gull with one wing extended"
          caption="Adult gull with the colour ring."
          width={1200}
          height={1600}
        />

        <h4 className={H4}>Catching adults</h4>

        <p className={P}>
          Catching adult gulls is something of an art form; at times it can even feel like an Olympic
          sport. In 2026, we used three main capture methods, each with its own advantages and
          challenges. No single technique works in every situation, so combining all three gives us
          the best chance of catching birds safely and efficiently, even if it makes for a long and
          exhausting weekend.
        </p>

        <h5 className={H5}>Hand catching</h5>

        <p className={P}>
          The first method is the opportunistic hand catch. This involves a trained volunteer quietly
          approaching and safely catching a gull using nothing but their hands. In reality, it is much
          harder than it sounds and depends heavily on the skill, and perhaps a little luck, of the
          catcher. So far, only a handful of people have managed to master this approach!
        </p>

        <p className={P}>
          This year, the undisputed champion was Becky, who managed a spectacular catch worthy of an
          action film, plucking a gull straight out of the air.
        </p>

        <Figure
          src="/about/2026/becky-night-catch.webp"
          alt="Becky holding a gull she caught by hand at night"
          caption="Becky during night ringing."
          width={1200}
          height={1600}
        />

        <h5 className={H5}>Lamping</h5>

        <p className={P}>
          The second method is lamping. At night, a powerful torch is used to temporarily dazzle an
          adult gull. During those few moments, the bird becomes less active, allowing one of the team
          to approach and safely catch it with a handnet.
        </p>

        <h5 className={H5}>Nest traps</h5>

        <p className={P}>
          Our third method uses specially designed nest traps. While an adult is away from its nest, a
          wire trap is carefully placed over the eggs. The team then retreats to a safe distance and
          waits patiently for the adult to return. Once the bird settles back onto the nest and
          resumes incubating, the trap door is closed, and the adult is carefully removed. This method
          requires plenty of patience. Much of the time is spent crouched in the grass, trying to
          convince a suspicious herring gull that you are completely uninterested in what it is doing.
          Usually, the gull is just as determined to outwait you.
        </p>

        <p className={P}>
          As with every aspect of the project, bird welfare comes first. Strict time limits are
          followed to ensure that neither the adults nor the eggs are placed at risk.
        </p>

        <Figure
          src="/about/2026/nest-trap.webp"
          alt="Volunteers standing beside a wire nest trap on the grass, lighthouse in the distance"
          caption="One sub-team setting up a nest trap."
          width={1440}
          height={1085}
        />

        <h5 className={H5}>Processing the birds</h5>

        <p className={P}>
          Once safely caught, each gull receives its metal BTO ring and unique colour ring before a
          series of biometric measurements are taken, including weight, wing length, bill length and
          bill depth.
        </p>

        <p className={P}>
          These measurements provide valuable information on the condition of the adults and help us
          monitor the health of the colony over time. The data collected this year will also
          contribute to future work investigating adult diet, where birds forage, and how these
          factors may influence chick survival.
        </p>

        <FigurePair
          images={[
            { src: '/about/2026/molly-training.webp', alt: 'Molly being trained to ring a gull', width: 1200, height: 1600 },
            { src: '/about/2026/mathew-training.webp', alt: 'Mathew being trained to ring a gull', width: 1200, height: 1600 },
          ]}
          caption="Molly (16) and Mathew (8) being trained to become the new generation of gull ringers."
        />

        <p className={P}>
          Once processing is complete, the gull is released to return to its nest, hopefully without
          holding too much of a grudge against the team.
        </p>

        <p className={P}>
          For the ringers, however, there is one final tradition before calling it a day: a well-earned
          tiramisu and a pint at The Gull and Leek.
        </p>

        <h3 className={H3}>Chick Ringing 2026</h3>

        <p className={P}>
          The final trip of the breeding season is the chick ringing weekend, providing the final
          piece of the puzzle. By ringing chicks before they fledge, we can follow their movements as
          they leave the island, discover where they spend their early years, and learn whether, and
          when, they eventually return to Flat Holm to breed.
        </p>

        <p className={P}>
          Because these birds are ringed at a known age, every future sighting provides exceptionally
          accurate information on survival, recruitment and longevity. The chick ringing weekend
          therefore provides some of the most valuable data collected during the season, and, although
          exhausting, it is undoubtedly one of the most rewarding.
        </p>

        <h4 className={H4}>Friday morning</h4>

        <p className={P}>
          We arrived on Friday morning and, after dropping our bags and guzzling a quick cup of tea,
          got straight to work.
        </p>

        <p className={P}>
          Going into the weekend, we expected a relatively poor year for lesser black-backed gull
          chicks. These birds are particularly vulnerable to prolonged drought and heatwaves, both of
          which can reduce breeding success. Despite the hot weather, however, observed chick
          mortality was lower than we had anticipated. This was likely helped by the tremendous
          efforts of the Flat Holm staff and volunteers, who placed and regularly refilled water dishes
          across the island throughout the breeding season.
        </p>

        <p className={P}>
          As always, the island had plenty more wildlife to enjoy. Alongside the gulls, we recorded a
          Great black-backed gull nest near the landing, numerous Painted Lady butterflies (Dr Richard
          Facey couldn&apos;t stop being impressed by the amount of these), a Hummingbird Hawk-moth in
          the hostel garden, a flock of 17 Starlings, Greenfinches, Woodpigeons, Ravens, Linnets,
          Meadow pipits and many others.
        </p>

        <h4 className={H4}>Searching for lesser black-backed gull chicks</h4>

        <p className={P}>
          Our first task was to search the centre of the island, where the largest colonies of lesser
          black-backed gulls breed.
        </p>

        <p className={P}>
          Finding chicks is rarely straightforward. They hide remarkably well amongst dried wild
          parsnip, bramble thickets and dense nettle patches, certainly not the most comfortable
          habitat for the ringers either! In the baking sun, chicks were usually tucked away in the
          shade, often giving themselves away only by their calls rather than by sight.
        </p>

        <p className={P}>
          The island’s old artillery bunkers proved especially productive, with their sheltered
          corners and countless hidey-holes providing ideal places for growing chicks.
        </p>

        <Figure
          src="/about/2026/wild-parsnip.webp"
          alt="A field of dried wild parsnip stems with the island lighthouse and gulls in the sky behind"
          caption="Dried-up wild parsnip"
          width={1200}
          height={1600}
        />

        <h4 className={H4}>Herring gull chicks</h4>

        <p className={P}>
          After spending the first day and the following morning searching the vegetated areas of the
          island for lesser black-backed gull chicks, we turned our attention to the herring gulls
          breeding around the beaches.
        </p>

        <p className={P}>
          These chicks proved every bit as talented at hiding. Tucked amongst boulders and cliff faces,
          they blended almost perfectly with their surroundings and often required excellent teamwork
          to catch safely, particularly on the steeper parts of the coastline.
        </p>

        <p className={P}>
          Their grey plumage contrasts with the warmer brown tones of the lesser black-backed gull
          chicks, with each species beautifully camouflaged for its preferred habitat.
        </p>

        <Figure
          src="/about/2026/camouflaged-chick.webp"
          alt="Well-camouflaged herring gull chick amongst rocks"
          caption="Very well-camouflaged herring gull chick, can you spot it?"
          width={1200}
          height={1600}
        />

        <h4 className={H4}>Ringing after dark</h4>

        <p className={P}>As daylight faded, the work continued.</p>

        <p className={P}>
          Although we only caught a small number of adult gulls during the night, the technique proved
          highly effective for locating and catching chicks. Night ringing allowed us to add
          substantially to the weekend’s totals while giving us the opportunity to work in the cooler
          evening temperatures.
        </p>

        <Figure
          src="/about/2026/ringing-after-dark.webp"
          alt="The ringing team gathered around a bright light after dark"
          caption="Team ringing after dark"
          width={586}
          height={969}
        />

        <p className={P}>
          While ringing chicks provides invaluable information on juvenile survival and dispersal,
          many young birds do not survive their first few years of life. Ringing breeding adults
          allows us to follow birds that have already reached adulthood, providing much more robust
          information on adult survival, longevity, breeding-site fidelity, and the factors that
          influence the long-term stability of the colony. This is why the dedicated adult ringing trip
          has become such an important part of the project.
        </p>

        <p className={P}>
          By the end of the weekend, we had exceeded our target of 300 colour-ringed birds, ringing a
          total of 319.
        </p>

        <h3 className={H3}>Understanding the colony’s health</h3>

        <p className={P}>
          The work carried out on Flat Holm is about much more than ringing birds. It allows us to
          monitor the health of the colony and identify the challenges it is facing.
        </p>

        <p className={P}>
          Although the colony continues to support nationally important numbers of breeding gulls,
          there are clear signs that it is not doing as well as it did in previous decades. In recent
          years, we have observed increasing numbers of underweight chicks and what appears to be
          higher chick mortality than was historically seen on the island.
        </p>

        <p className={P}>
          The reasons behind these changes are unlikely to be simple. Like many seabird colonies, Flat
          Holm’s gulls face a combination of pressures, and understanding how these interact has become
          one of the project’s main priorities.
        </p>

        <p className={P}>
          One major change has been the closure of the Cardiff landfill in 2021. Historically, this
          provided an easily accessible food source for many gulls breeding around the Bristol
          Channel. Although the birds continue to exploit food waste within Cardiff, what they now
          bring back to the colony appears to include increasing amounts of low-quality human refuse.
        </p>

        <p className={P}>
          Pizza crusts, chicken bones, plastic and other discarded items are regularly found around the
          colony. While these observations alone cannot tell us exactly what the birds are eating, or
          whether diet is driving the decline, they highlight why continued monitoring and further
          research are so important.
        </p>

        <Figure
          src="/about/2026/gull-toy.webp"
          alt="A green plastic toy found among the vegetation"
          caption="Toy brought to island by the gulls"
          width={1600}
          height={1200}
        />

        <h4 className={H4}>Looking ahead</h4>

        <p className={P}>
          One of the biggest questions we now face is understanding why chicks die before fledging.
          Some chick mortality is entirely natural, but if mortality is increasing, we need to
          understand both when chicks are dying and why.
        </p>

        <Figure
          src="/about/2026/measuring-dead-chick.webp"
          alt="Volunteer measuring a dead chick"
          caption="Picture by Amelie, Flat Holm volunteer, measuring a still warm dead chick!"
          width={768}
          height={1024}
        />

        <p className={P}>
          For that reason, 2026 saw the introduction of a new chick mortality monitoring programme.
          Throughout the breeding season, Flat Holm staff and volunteers have been recording every dead
          chick they encounter, collecting biometric measurements and documenting where and when each
          bird is found.
        </p>

        <p className={P}>
          Several factors may contribute to chick mortality, including prolonged heatwaves, limited
          access to fresh water, poor diet and cannibalism. One of those causes has already been
          captured on camera.
        </p>

        <FigurePair
          images={[
            { src: '/about/2026/camera-trap-predation.webp', alt: 'Camera trap image of an adult gull predating a young bird', width: 1600, height: 1200 },
            { src: '/about/2026/predated-chick-injuries.webp', alt: 'Injuries found on a predated chick', width: 1600, height: 1200 },
          ]}
          caption="Adult lesser predating a young bird captured on a camera trap and later found with injuries."
        />

        <p className={P}>
          Images like this provide valuable evidence of behaviour that is rarely witnessed directly.
          However, they also remind us that one photograph cannot explain what is happening across the
          whole colony. Cannibalism may play a role, but understanding how often it occurs, when it
          occurs, and how important it is compared with other pressures requires long-term monitoring.
        </p>

        <Figure
          src="/about/2026/ringed-leg.webp"
          alt="Colour-ringed leg found on a predated chick"
          caption="A leg found on a chick predated a few weeks after ringing"
          width={1600}
          height={1200}
        />

        <p className={P}>
          Sometimes, all that remains of a chick is a colour-ringed leg. Discoveries like this help us
          piece together what has happened after ringing and provide valuable information on survival
          and mortality. The next step is to secure funding to investigate these questions in greater
          detail. By combining chick mortality monitoring with ringing data, diet studies and adult
          foraging ecology, we hope to better understand the factors affecting breeding success and
          help guide the future conservation of Flat Holm’s gulls.
        </p>

        <h4 className={H4}>Report a colour-ringed gull</h4>

        <p className={P}>
          The work doesn’t stop when the birds leave the island. Every colour-ring sighting helps us
          better understand the movements, migration and survival of Flat Holm’s gulls. Reports from
          birdwatchers, photographers and researchers across the UK, Europe and North Africa all
          contribute to this long-term project.
        </p>

        <p className={P}>If you spot one of our colour-ringed gulls, we’d love to hear from you.</p>

        <p className={P}>
          Report your sighting at:{' '}
          <Link to="/" className="font-medium text-teal-deep underline">
            flatholmgulls.com
          </Link>
        </p>

        <Figure
          src="/about/2026/report-sighting-screenshot.webp"
          alt="Record a sighting page on the Flat Holm Gulls website"
          caption="Report your sighting at flatholmgulls.com"
          width={1599}
          height={1074}
        />

        <h3 className={H3}>The 2026 chapter closes</h3>

        <p className={P}>
          With another breeding season coming to an end, the 2026 chapter of the Flat Holm Colour
          Ringing Project closes, and planning is already underway for 2027.
        </p>

        <p className={P}>
          None of this work would be possible without the dedication of the incredible volunteers,
          licensed ringers and Flat Holm staff who give up their time to make the project happen year
          after year. Whether counting nests, searching for chicks in prickly vegetation, patiently
          waiting beside nest traps, or recording colour-ring sightings throughout the season, every
          contribution plays an important part in building this remarkable long-term dataset.
        </p>

        <p className={P}>
          A special thank you also goes to the project leads, Dr Richard Facey and Dr Aurora Gonzalo
          Tarodo, whose leadership, enthusiasm and countless hours of work continue to drive the
          project forward.
        </p>

        <p className={P}>
          The information collected over more than three decades is invaluable. Every bird ringed,
          every colour ring read and every observation submitted adds another piece to the story,
          helping us better understand the lives of Flat Holm’s gulls and providing the evidence needed
          to conserve this nationally important colony for the future.
        </p>

        <p className={P}>Until next year… see ya!</p>

        <Figure
          src="/about/2026/adult-ringing-team.webp"
          alt="Group photo of the 2026 adult ringing team at the harbour"
          caption="The 2026 adult ringing team."
          width={1600}
          height={1200}
        />

        <TeamList names={TEAM_ADULT_2026} />

        <Figure
          src="/about/2026/chick-ringing-team.webp"
          alt="Group photo of the 2026 chick ringing team on the island"
          caption="The 2026 chick ringing team."
          width={1339}
          height={791}
        />

        <TeamList names={TEAM_CHICK_2026} />

        <p className="mt-10 text-right text-[13px] text-sand">
          Post written by Annie Booker, Katie Prescott, Thomas Faulkner and Aurora Gonzalo Tarodo
        </p>
      </article>

      <article className="mx-auto max-w-[820px] rounded-2xl border border-line bg-cream p-6 shadow-[0_6px_22px_rgba(20,38,47,0.07)] md:p-8">
        <CardHeading title="The 2025 field season" year="2025" />

        <h3 className={H3}>Introduction</h3>

        <p className={P}>
          Flat Holm (Ynys Echni) is an island just 5 miles from Cardiff Bay, situated in the Bristol
          channel. It is designated as Local Nature Reserve, Site of Special Scientific Interest
          (SSSI) and Special Protection Area (SPA) and supports a wealth of history and wildlife.
        </p>

        <p className={P}>
          Home to an abundance of wildlife, the island is particularly notable for its breeding
          colony of Lesser black-backed gulls (Larus fuscus). This amber-listed species under the
          Birds of Conservation Concern 5 (BOCC) breeds on the Atlantic and Arctic coasts of Europe
          with the UK supporting around 40% of the European population (RSPB 2025). The island is
          also home to other species of breeding gulls, including Herring gulls (Larus argentatus),
          and a couple of Great black-backed gulls (Larus marinus), making this site all the more
          rich.
        </p>

        <p className={P}>
          Sadly, since the 1980s, Lesser black-backed gulls have suffered a huge national decline. At
          rural and coastal colonies in particular, reduced breeding success has been linked to the
          loss of food sources following closures of landfill sites and reductions in fisheries
          discards (Ross-Smith et al. 2014). We suspect that the loss of food sources plays a huge
          part in both reducing breeding success, and the longevity of these gulls. With these birds
          struggling at a national scale the conservation and monitoring work on Flat Holm has become
          increasingly important. Since the 1990s the Flat Holm Ringing group has been dedicated to
          improving our understanding of this breeding population and identifying ways to support its
          recovery.
        </p>

        <h3 className={H3}>Flat Holm colour-ringing project</h3>

        <p className={P}>
          The Flat Holm colour-ringing project uses a range of survey and data-collection methods to
          monitor and better understand the island’s gull populations, now standing at just over
          1,500 pairs of Lesser Black-backed Gulls and several hundred Herring Gulls. The project
          works closely with the island warden and a dedicated team of volunteers to ensure the
          continuity of this long-term monitoring effort.
        </p>

        <Figure
          src="/about/gull.webp"
          alt="Oldest Lesser black-backed gull of the Flat Holm colony"
          caption="Photo by Thijs Horst / Oldest Lesser black-backed gull of the Flat Holm Gull colony"
          width={1200}
          height={800}
        />

        <p className={P}>
          This long-term effort has generated a detailed picture of individual life histories,
          movement patterns, and survival, offering insights that would not be possible without
          continuous monitoring. In the image above we see our oldest known Lesser black-backed gull,
          ringed as a chick in 1993, which has been resighted in Quarteira, Portugal regularly over
          the years. This bird is a prime example of the species’ potential longevity, currently 33
          years old.
        </p>

        <p className={P}>
          Through annual visits to the island, the project aims to provide regular monitoring of
          these breeding birds, and track any changes such as inclines/declines in the colony’s size
          and its general health.
        </p>

        <h3 className={H3}>Nest counts</h3>

        <p className={P}>
          The nest count is normally the first of the visits for data collection. It’s useful to
          assess the population density and the amount of eggs being laid in each nest. Historically
          the project and its volunteers conduct an annual nest count every year at the beginning of
          the breeding season, but this did not happen in 2025. However, in 2024, 1503 Lesser
          black-backed gull nests, and 242 Herring gull nests were counted. We believe that many of
          the Herring gull nests that lie on the beaches/coastal parts of the island are not being
          counted, so to help improve the accuracy moving forward we will be using thermal drones to
          count the nests.
        </p>

        <Figure src="/about/eggs.webp" alt="Collection of nests" caption="Collection of nests in 2024" width={1200} height={1200} />

        <h3 className={H3}>Chick ringing</h3>

        <p className={P}>
          Arguably the most important trip is the ringing of the chicks, this happens when the colony
          is well into the breeding season and chicks are beginning to fill the island. Bird ringing
          is the process of fitting a lightweight, uniquely numbered metal ring onto a bird’s leg to
          identify and track individuals. This is done through the British Trust of Ornithology and
          carried out by trained professionals who play a big part in the project each year. Since the
          project began a total of 4904 gulls have been ringed, 4703 lesser black-backed gulls and
          201 Herring gulls. Importantly, these birds are fitted with both a colour and metal ring,
          the addition of a colour ring helps the bird to be identified as they can easily be read
          through binoculars, a scope or a camera lense. This can help track where the chicks go, if
          they make it off the island at all.
        </p>

        <p className={P}>
          It is normal that not every chick makes it, and is equally important data, so later in the
          breeding season a count of chick mortalities posteriori is carried out by the warden and
          the island’s volunteers. In 2025 this count was carried out on August 31st and counted 150
          dead chicks. We believe this count was conducted quite late, so a new methodology will be
          put in place for next year, where daily checks will take place with dead chick’s wings cut
          to prevent recounts.
        </p>

        <h3 className={H3}>Ringing trip 2025</h3>

        <Figure
          src="/about/group.webp"
          alt="Group photo of the 2025 ringing team gathered around a tractor on the island"
          caption="Ringing team 2025"
          width={1200}
          height={900}
        />

        <p className={P}>
          At the heart of the project lies the brilliant volunteers and bird ringers, who without we
          would not have these important data sets. With the project currently being steerheaded by
          Dr Richard Facey and Dr Aurora Gonzalo Tarodo.
        </p>

        <p className={P}>
          Every year a core team of ringers, governed by the British trust of Ornithology BTO, go to
          the island with volunteers and trainee bird ringers to ring the chicks and a handful of the
          adults. In the year 2025 the team consisted of the following:
        </p>

        <ul className="mb-4 grid grid-cols-1 gap-x-6 gap-y-1 text-[15px] text-slate sm:grid-cols-2">
          {TEAM_2025.map((name) => (
            <li key={name} className="flex items-center gap-2">
              <span className="h-[5px] w-[5px] flex-none rounded-full bg-teal" />
              {name}
            </li>
          ))}
        </ul>

        <p className={P}>
          Over a few days the team aims to ring as many chicks as possible, while collecting
          biometric measurements for later study, and assess the general condition of the birds. As
          trained individuals this process is carried out in the most efficient way possible, and
          requires much hard work and concentration. This year&apos;s trip finished with the ringing
          of 324 birds, 264 Lesser black-backed gulls and 33 Herring gulls. Including 7 adult birds.
        </p>

        <p className={P}>The information gathered, and what it helps us understand is worth it’s weight in gold.</p>

        <Figure
          src="/about/wing.webp"
          alt="Close-up of an adult lesser black-backed gull's spread wing"
          caption="Adult Lesser black-backed gull wing"
          width={1200}
          height={900}
        />

        <h3 className={H3}>Wider regional context</h3>

        <p className={P}>
          The work doesn’t stop on the island. Tracking the journeys and migration of the birds when
          they leave the island is key to understanding the colony and their wider regional context.
          Colour rings specially, allows us to receive sightings from all over Europe and the north
          of Africa.
        </p>

        <p className={P}>
          Any sightings can be submitted here:{' '}
          <a
            href="https://flatholmgulls.com/ReportBird"
            target="_blank"
            rel="noopener noreferrer"
            className="font-medium text-teal-deep underline"
          >
            Flat Holm Gulls Project Webpage
          </a>
        </p>

        <figure className="my-6">
          <div className="h-[460px] w-full overflow-hidden rounded-xl border border-line shadow-[0_4px_16px_rgba(20,38,47,0.1)]">
            <SightingsMap />
          </div>
          <figcaption className="mt-2 text-center text-[13px] italic text-sand">
            Colour-ring re-sightings logged in 2025
          </figcaption>
        </figure>

        <h3 className={H3}>The Colony’s current health</h3>

        <p className={P}>
          We know the colony isn’t doing as well as it was in earlier years, this year we saw that the
          chicks were smaller and grew on a lesser diet than is ideal, and from evidence on the island
          we can guess what sort of things the chicks are eating. Due to Flat Holm’s proximity to
          Cardiff bay, we believe the city landfill site played a role in the nutrition of the chicks
          before it’s closure in 2021. So although now the bins of Cardiff city make for easy
          pickings, it is not the ideal diet for these birds. What we are seeing suggests the birds
          are feeding on a lot of low quality food and rubbish, and bringing this back to the island
          to feed young. Lots of pizza, plastic and chicken bones are found on the island, and
          although this cannot be conclusive data, it is another reason why the work being done by The
          Flat Holm Gull project is crucial to the longevity of this colony. Only through further
          trips and monitoring can we pinpoint exactly what is causing this decline. But what we do
          know is that it will be crucial for these birds in the following years to continue to
          protect their habitat on this island and what remains of their food sources.
        </p>

        <h3 className={H3}>Future Work</h3>

        <p className={P}>
          The project looks to improve certain processes and methodologies to help provide a more
          accurate insight into the gull colony on Flat Holm island. With the implementation of
          thermal drones for the annual nest count, and a new methodology for mortality counts. There
          is still so much more to understand and to help improve the island each year before the
          gulls return for breeding.
        </p>

        <p className="mt-10 text-right text-[13px] text-sand">Written by Annie Booker</p>
      </article>
    </div>
  );
}
