import { NavGroup } from '../nav.config';

export interface CommandItem {
  label: string;
  hint: string;
  route: string;
  group: string;
}

/** Flatten visible navigation into palette entries, matching page label or group name. */
export function searchPages(groups: NavGroup[], query: string, limit = 8): CommandItem[] {
  const q = query.trim().toLowerCase();
  const all: CommandItem[] = groups.flatMap(group =>
    group.items.map(item => ({ label: item.label, hint: group.label, route: item.route, group: 'Go to' })));

  if (!q) return all.slice(0, limit);
  return all
    .filter(item => `${item.label} ${item.hint}`.toLowerCase().includes(q))
    .slice(0, limit);
}
