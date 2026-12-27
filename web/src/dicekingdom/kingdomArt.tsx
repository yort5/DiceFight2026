// Small art the mobile home and the side pages share: line icons, the crown,
// the coin, the pack. The styles are in mobileHome.css, under
// `:is(.dk-mobile, .dkp)`.
import type { CSSProperties, ReactNode } from "react";
import { paintingSrc } from "./cardArt";

// ---- Small line icons (24 grid, currentColor) ----

export function Line({ size = 22, children }: { size?: number; children: ReactNode }) {
  return (
    <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2}
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {children}
    </svg>
  );
}
export const BackIcon = () => <Line><path d="M14.5 5 7.5 12l7 7" /></Line>;
export const CheckIcon = ({ size = 14 }: { size?: number }) => <Line size={size}><path d="M5 12.5 9.5 17 19 7.5" /></Line>;
export const LockIcon = ({ size = 16 }: { size?: number }) => (
  <Line size={size}>
    <rect x="5" y="10.5" width="14" height="10" rx="2.5" />
    <path d="M8.5 10.5V8a3.5 3.5 0 0 1 7 0v2.5" />
  </Line>
);
export const BuilderIcon = ({ size }: { size?: number }) => (
  <Line size={size}>
    <rect x="3.5" y="3.5" width="7" height="7" rx="2" />
    <rect x="13.5" y="3.5" width="7" height="7" rx="2" />
    <rect x="3.5" y="13.5" width="7" height="7" rx="2" />
    <path d="M17 14v6M14 17h6" />
  </Line>
);
export const PawIcon = ({ size = 18 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
    <ellipse cx="6" cy="10.5" rx="2" ry="2.6" />
    <ellipse cx="10" cy="6.5" rx="2" ry="2.7" />
    <ellipse cx="14.5" cy="6.5" rx="2" ry="2.7" />
    <ellipse cx="18.3" cy="10.5" rx="2" ry="2.6" />
    <path d="M12.2 11.5c-3 0-5.7 3.3-5.7 5.8 0 1.6 1.2 2.5 2.7 2.5 1.2 0 2-.6 3-.6s1.8.6 3 .6c1.5 0 2.7-.9 2.7-2.5 0-2.5-2.7-5.8-5.7-5.8z" />
  </svg>
);
export const CoinIcon = ({ size = 18 }: { size?: number }) => (
  <svg width={size} height={size} viewBox="0 0 24 24" aria-hidden="true">
    <circle cx="12" cy="12" r="10" fill="currentColor" />
    <circle cx="12" cy="12" r="6.6" fill="none" stroke="rgba(0,0,0,0.28)" strokeWidth="1.6" />
    <path d="M12 8.3l1.1 2.3 2.5.3-1.8 1.7.5 2.5-2.3-1.2-2.3 1.2.5-2.5-1.8-1.7 2.5-.3z" fill="rgba(0,0,0,0.3)" />
  </svg>
);

/** An energy's colour as `--tone`, for a tile that takes its tint from one. */
export const tone = (energy: string): CSSProperties => ({ ["--tone" as string]: `var(--${energy.toLowerCase()})` });

/** A filled crown: on the logo's K, the boss tile, the ladder's rungs. */
export function Crown({ className }: { className?: string }) {
  return (
    <svg className={`dkh-crown${className ? ` ${className}` : ""}`} viewBox="-2 -2 48 36" aria-hidden="true">
      <path className="dkh-crown-body" d="M6 30 3 9l10 8L22 3l9 14 10-8-3 21z" />
      <path className="dkh-crown-band" d="M9 24.5h26" />
      <circle cx="3" cy="9" r="2.6" />
      <circle cx="22" cy="3" r="2.6" />
      <circle cx="41" cy="9" r="2.6" />
    </svg>
  );
}

// The card that stands for each boss - one from its team (the server's
// DiceKingdomBosses.cs). A boss not listed shows its first painted card.
export const BOSS_FACES: Record<string, string> = {
  "tag-jubilee": "DPS027", // Tasmanian Devil
  "xmen-colossus": "DK-EYE-06", // Basilisk
  sidekicks: "THOR036", // Moose
};

/**
 * A pack: a manila envelope, its flap tied down with string round two paper
 * buttons (user, 2026-12-27: "let's make the packs look like manila
 * envelopes"). The parts have classes so opening one (kingdomPages.css,
 * .is-tearing) can undo the string, lift the flap and raise the cards: the
 * flap is drawn twice, down in front of the cards and up behind them.
 */
export function Envelope({ label }: { label: string }) {
  return (
    <svg className="dkh-envelope" viewBox="0 0 120 160" aria-hidden="true">
      <path className="dke-flap-up" d="M3 22 20 -22Q22 -26 27 -26H93Q98 -26 100 -22L117 22Z" fill="#d3a95f" stroke="#8f6a2e" strokeWidth="1" />
      <path d="M2 21H118V157H2Z" fill="#b98d46" />
      <g className="dke-cards">
        <rect x="18" y="30" width="78" height="110" rx="4" fill="#7a2a1e" stroke="#3f120b" transform="rotate(-3 57 85)" />
        <rect x="23" y="27" width="78" height="110" rx="4" fill="#7a2a1e" stroke="#3f120b" transform="rotate(2.5 62 82)" />
        <rect x="21" y="25" width="78" height="110" rx="4" fill="#7a2a1e" stroke="#3f120b" />
        <rect x="25.5" y="29.5" width="69" height="101" rx="2" fill="none" stroke="#d9b26a" strokeWidth="1.4" />
      </g>
      {/* The front: a sheet folded over at the sides and foot. */}
      <path d="M2 20.5H118V155Q118 158 115 158H5Q2 158 2 155Z" fill="#e0bb74" stroke="#8f6a2e" strokeWidth="1" />
      <path d="M2.5 157 46 112H74L117.5 157M8.5 21V151M111.5 21V151" fill="none" stroke="#a67c3a" strokeWidth="1" opacity="0.55" />
      <text className="dke-label" x="60" y="104" textAnchor="middle">{label}</text>
      <g className="dke-flap-down">
        <path d="M2.5 20.5 19 66Q21 71 26 71H94Q99 71 101 66L117.5 20.5Z" fill="#000" opacity="0.18" transform="translate(0 2.5)" />
        <path d="M2.5 20.5 19 66Q21 71 26 71H94Q99 71 101 66L117.5 20.5Z" fill="#e8c581" stroke="#8f6a2e" strokeWidth="1" />
      </g>
      <g className="dke-tie">
        <circle cx="60" cy="58" r="6.5" fill="#a8321f" stroke="#6d1a0e" />
        <circle cx="60" cy="83" r="6.5" fill="#a8321f" stroke="#6d1a0e" />
        <path className="dke-string" pathLength={100} d="M53 58C52 49 68 49 67 58C66 66 54 74 53 83C52 92 68 92 67 83C66 74 54 66 53 58C53 51 66 51 66.500 58C66 67 55 75 54 83C54 91 66 91 70 86L78 95"
          fill="none" stroke="#f3e6c8" strokeWidth="1.7" strokeLinecap="round" />
        <circle cx="60" cy="58" r="1.8" fill="#d9b26a" />
        <circle cx="60" cy="83" r="1.8" fill="#d9b26a" />
      </g>
    </svg>
  );
}

/** A pack with two cards beside it, for a corner of the page. */
export function PackArt() {
  return (
    <span className="dkh-art dkh-art-pack" aria-hidden="true">
      <img className="is-a" src={paintingSrc("DK-WING-08")!} alt="" loading="lazy" />
      <img className="is-b" src={paintingSrc("CW054")!} alt="" loading="lazy" />
      <span className="dkh-pack"><Envelope label="Set 1" /></span>
    </span>
  );
}
