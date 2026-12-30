import { KeywordText } from "../KeywordPreview";
import { useState, type ReactNode } from "react";
import { CHARACTER_ICONS, EnergyBadge } from "./icons";
import type { Die } from "./types";
import type { AbilityCommand, AbilityOptions } from "./sharedAbilities";

interface Props {
  variant: "desktop" | "mobile";
  abilities: AbilityOptions;
  onExecute: (command: AbilityCommand) => void;
  nameOf: (die: Die) => string;
  actionTextOf: (die: Die) => string | null | undefined;
  renderDie: (die: Die) => ReactNode;
}

// Global text arrives from the API as plain text (for example, "Pay 1 Shell").
// Replace only energy names used in payment costs with the existing glyphs.
function globalTextWithEnergyIcons(text: string): ReactNode {
  const costPattern = /\b(Pay\s+\d+\s+)(Claw|Shell|Wing|Eye|Wild)\b/g;
  const content: ReactNode[] = [];
  let lastIndex = 0;

  for (const match of text.matchAll(costPattern)) {
    const index = match.index;
    content.push(<KeywordText key={`text-${index}`} text={text.slice(lastIndex, index)} />, match[1]);
    content.push(
      <span key={index} title={match[2]} aria-label={`${match[2]} energy`}
        style={{ display: "inline-flex", verticalAlign: "middle", margin: "0 2px" }}>
        <EnergyBadge type={match[2]} size={13} />
      </span>
    );
    lastIndex = index + match[0].length;
  }

  if (content.length === 0) return <KeywordText text={text} />;
  content.push(<KeywordText key="text-tail" text={text.slice(lastIndex)} />);
  return content;
}

// One data-driven list of Global and action-die abilities. The wrapper
// class controls placement and appearance, not which abilities exist.
export function SharedAbilityPanel({ variant, abilities, onExecute, nameOf, actionTextOf, renderDie }: Props) {
  const [openText, setOpenText] = useState<string | null>(null);
  // On mobile a Use takes two taps: the first opens what it does with
  // Cancel and Use, so a stray tap spends nothing (user, 2026-11-20: "no
  // way to cancel a global if I accidentally clicked 'use'. I was trying
  // to buy Mutation but ended up using the global").
  const [confirming, setConfirming] = useState<string | null>(null);
  const closeAll = () => { setConfirming(null); setOpenText(null); };
  const confirmRow = (key: string, label: string, command: AbilityCommand) => (confirming === key || openText === key) && (
    <div className="dkm-use-confirm">
      <button type="button" className="dkm-use-cancel" onClick={closeAll}>Cancel</button>
      <button type="button" className="dkm-inspect-action dkm-use-go" onClick={() => { closeAll(); onExecute(command); }}>{label}</button>
    </div>
  );
  const use = (key: string, command: AbilityCommand | null) => {
    if (!command) return;
    if (variant === "desktop") { onExecute(command); return; }
    setConfirming(confirming === key ? null : key);
  };
  const costOf = (g: AbilityOptions["globals"][number], size: number) => (
    <span className="dkm-global-cost">
      {Array.from({ length: g.global.cost }, (_, i) =>
        g.global.energyType ? <EnergyBadge key={i} type={g.global.energyType} size={size} /> : null)}
    </span>
  );
  // Mobile: a name and its cost each, in a line that wraps, and one panel
  // under them for whichever is tapped (user, 2026-12-26: "The globals now
  // take up too much space.... especially once we might have more of them").
  const shown = variant === "mobile" ? abilities.globals.find((g) => g.card.id === openText) : undefined;
  const mobileGlobals = () => (
    <div className="dkm-globals">
      <div className="dkm-global-tabs">
        <span className="dkm-global-title">Globals</span>
        {abilities.globals.length === 0 && <span className="dkm-global-empty">none in play yet</span>}
        {abilities.globals.map((g) => (
          <button key={g.card.id} type="button" className={`dkm-global-tab${g.command ? " is-ready" : ""}`}
            aria-expanded={shown === g} title={g.blocked ?? undefined}
            onClick={() => setOpenText(shown === g ? null : g.card.id)}>
            {g.card.name}
            {costOf(g, 15)}
          </button>
        ))}
      </div>
      {shown && (
        <div className="dkm-global-open">
          <p className="dkm-global-text">{globalTextWithEnergyIcons(shown.global.text)}</p>
          {!shown.command && shown.blocked && shown.blocked !== "…" && <p className="dkm-global-blocked">{shown.blocked}.</p>}
          {shown.command && confirmRow(shown.card.id, shown.global.cost > 0 ? `Use for ${shown.global.cost}` : "Use it", shown.command)}
        </div>
      )}
    </div>
  );
  return (
    <div className={variant === "mobile" ? "dkm-global-rail" : "dk-desktop-ability-rail"}>
      {variant === "mobile" ? mobileGlobals() : <>
      <div className="dkm-global-caption">
        <span className="dkm-global-title">Global Abilities</span>
        <span className="dkm-global-note">either player</span>
      </div>
      {abilities.globals.length === 0 && <div className="dkm-global-empty">No Global abilities in this game.</div>}
      <div className="dkm-global-list">
        {abilities.globals.map((g) => {
          const Icon = CHARACTER_ICONS[g.card.id];
          return <div key={g.card.id} className="dkm-global-item">
            <div className="dkm-global-name" style={{ cursor: "default" }}>
              <span className="dkm-global-icon">{Icon && <Icon size={18} />}</span>
              <span>{g.card.name}</span>
              {costOf(g, 12)}
            </div>
            <button type="button" className="dkm-chip-btn dkm-global-use"
              disabled={g.command === null} title={g.blocked ?? undefined}
              onClick={() => g.command && onExecute(g.command)}>Use</button>
            <p className="dkm-global-text">{globalTextWithEnergyIcons(g.global.text)}</p>
          </div>;
        })}
      </div>
      </>}
      {abilities.actionDice.length > 0 && <div className="dkm-ready-actions">
        <span className="dkm-field-label">Your actions</span>
        {abilities.actionDice.map((a) => <div key={a.die.id} className="dkm-ready-action">
          {renderDie(a.die)}
          <div className="dkm-ready-action-body"><b>{nameOf(a.die)}</b><span><KeywordText text={actionTextOf(a.die) ?? ""} /></span>
            {a.doesNothing && <span className="dkm-global-blocked">{a.doesNothing}</span>}</div>
          <button type="button" className="dkm-chip-btn dkm-global-use"
            disabled={a.command === null} title={a.blocked ?? undefined} aria-expanded={confirming === `a:${a.die.id}` || undefined}
            onClick={() => use(`a:${a.die.id}`, a.command)}>Use</button>
          {a.command && confirmRow(`a:${a.die.id}`, `Use ${nameOf(a.die)}`, a.command)}
        </div>)}
      </div>}
      {variant === "desktop" && abilities.foresightDice.length > 0 && <div className="dkm-ready-actions">
        <span className="dkm-field-label">Foresight — reroll one Reserve die</span>
        {abilities.foresightDice.map((a) => <div key={a.die.id} className="dkm-ready-action">
          {renderDie(a.die)}
          <div className="dkm-ready-action-body"><b>{nameOf(a.die)}</b></div>
          <button type="button" className="dkm-chip-btn dkm-global-use"
            disabled={a.command === null} title={a.blocked ?? undefined}
            onClick={() => a.command && onExecute(a.command)}>Foresight</button>
        </div>)}
      </div>}
    </div>
  );
}
