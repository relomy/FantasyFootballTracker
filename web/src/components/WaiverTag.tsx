import { waiverLabel } from "@/lib/waivers";

/**
 * "W · Mon" for an On waivers league. The full local clear time is the hover title and the
 * screen-reader text, never the short tag alone.
 */
export function WaiverTag({
  clearsAt,
  className = "",
}: {
  clearsAt?: string;
  className?: string;
}) {
  const { short, full } = waiverLabel(clearsAt);
  return (
    <span title={full} className={`whitespace-nowrap ${className}`}>
      <span aria-hidden="true">{short}</span>
      <span className="sr-only">{full}</span>
    </span>
  );
}
