import { Search } from "lucide-react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { NO_POSITION, type MarketFilter } from "./filters";

export function MarketFilters({
  filter,
  positions,
  onChange,
}: {
  filter: MarketFilter;
  positions: string[];
  onChange: (next: MarketFilter) => void;
}) {
  return (
    <div className="mt-4 flex flex-wrap items-end gap-3">
      <div className="relative min-w-52 flex-1">
        <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
        <Input
          value={filter.query}
          onChange={(e) => onChange({ ...filter, query: e.target.value })}
          placeholder="Find a player..."
          aria-label="Find a player"
          className="pl-9"
        />
      </div>
      <div className="flex flex-col gap-1">
        <Label htmlFor="position" className="text-xs text-muted-foreground">
          Position
        </Label>
        <Select
          value={filter.position}
          onValueChange={(position) => onChange({ ...filter, position })}
        >
          <SelectTrigger id="position" className="w-[140px]">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={NO_POSITION}>All positions</SelectItem>
            {positions.map((p) => (
              <SelectItem key={p} value={p}>
                {p}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
    </div>
  );
}
