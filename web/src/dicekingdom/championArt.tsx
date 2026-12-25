// The Champions as pictures standing on the page (2026-12-25, the field
// journal): the Wolf is our own drawing; the others are cut from old
// natural-history plates until there are drawings of them too (credits in
// assets/journal/CREDITS.txt). To swap one in: a cut-out .webp over the old
// file. The flat glyphs (icons.tsx CHAMPION_ICONS) stay for tiny sizes and
// the desktop page.
import wolf from "./assets/journal/wolf.webp";
import armadillo from "./assets/journal/armadillo.webp";
import eagle from "./assets/journal/eagle.webp";
import owl from "./assets/journal/owl.webp";

const ART: Record<string, string> = { Wolf: wolf, Armadillo: armadillo, GoldenEagle: eagle, GreatHornedOwl: owl };

export const hasChampionArt = (id: string | null | undefined): boolean => !!id && id in ART;

/** Fills its box, standing on the bottom edge. */
export function ChampionArt({ id, alt = "", className }: { id: string; alt?: string; className?: string }) {
  return <img className={`dk-champ-art${className ? ` ${className}` : ""}`} src={ART[id]} alt={alt} draggable={false} />;
}
