// The pack's manila envelope (user, 2026-12-27: "let's make the packs look
// like manila envelopes", then "it could be more like the style around it -
// still looks a little cartoonish"): real-looking paper in layers, rendered
// by tools/art/envelope.py. Whole, it's a picture of a pack; when one is
// opened (PackOpening.tsx) cards slide between its back and its front.
// Styles: "The envelope" in mobileHome.css.
import type { ReactNode } from "react";
import back from "./assets/journal/env-back.webp";
import button from "./assets/journal/env-button.webp";
import flap from "./assets/journal/env-flap.webp";
import front from "./assets/journal/env-front.webp";
import open from "./assets/journal/env-open.webp";
import string from "./assets/journal/env-string.webp";

const Layer = ({ src, name }: { src: string; name: string }) => <img className={`dke-${name}`} src={src} alt="" draggable={false} />;

/** Behind the cards: the inside, and the flap once it's up. */
export function EnvelopeBack({ children }: { children?: ReactNode }) {
  return (
    <span className="dke is-back" aria-hidden="true">
      <Layer src={open} name="open" />
      <Layer src={back} name="body" />
      {children}
    </span>
  );
}

/** Before the cards: the front, what's stamped on it, the flap tied down over it. */
export function EnvelopeFront({ label }: { label: string }) {
  return (
    <span className="dke is-front" aria-hidden="true">
      <Layer src={front} name="body" />
      <span className="dke-label">{label}</span>
      <Layer src={button} name="button" />
      <Layer src={flap} name="flap" />
      <Layer src={string} name="string" />
    </span>
  );
}

/** A sealed one, as a picture. */
export const Envelope = EnvelopeFront;
