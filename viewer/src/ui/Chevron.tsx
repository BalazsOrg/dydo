/** The one arrow of everything that opens: it points down, and turns up while the thing is open. */
export function Chevron({ open = false }: { open?: boolean }) {
  return (
    <svg className={open ? 'chevron open' : 'chevron'} width="12" height="12" viewBox="0 0 12 12" aria-hidden="true">
      <path d="M2.5 4.25 6 7.75l3.5-3.5" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
