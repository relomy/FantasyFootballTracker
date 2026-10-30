import { useEffect, useRef, useState } from "react";
import { Sun, Moon, Monitor } from "lucide-react";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Label } from "@/components/ui/label";
import {
  applyMode,
  readMode,
  watchSystemTheme,
  writeMode,
  type ThemeMode,
} from "@/lib/theme";
import { Separator } from "@/components/ui/separator";

export default function ThemeToggle() {
  const [mode, setMode] = useState<ThemeMode>(readMode);
  const modeRef = useRef(mode);

  useEffect(() => {
    modeRef.current = mode;
    writeMode(mode);
    applyMode(mode);
  }, [mode]);

  useEffect(() => watchSystemTheme(() => modeRef.current), []);

  return (
    <div className="flex items-center gap-2">
      <Label htmlFor="theme" className="text-xs opacity-70">
        Theme
      </Label>
      <Select value={mode} onValueChange={(v: ThemeMode) => setMode(v)}>
        <SelectTrigger id="theme" className="w-[160px]">
          <SelectValue placeholder="Select theme" />
        </SelectTrigger>
        <SelectContent>
          <SelectItem value="light">
            <span className="inline-flex items-center gap-2">
              <Sun className="h-4 w-4" /> Light
            </span>
          </SelectItem>
          <SelectItem value="dark">
            <span className="inline-flex items-center gap-2">
              <Moon className="h-4 w-4" /> Dark
            </span>
          </SelectItem>
          <SelectItem value="system">
            <span className="inline-flex items-center gap-2">
              <Monitor className="h-4 w-4" /> System
            </span>
          </SelectItem>
        </SelectContent>
      </Select>
      <Separator orientation="vertical" className="mx-1 h-6" />
    </div>
  );
}
