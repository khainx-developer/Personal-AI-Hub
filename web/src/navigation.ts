export interface NavItem {
  readonly id: string;
  readonly label: string;
}

export const NAV_ITEMS: readonly NavItem[] = [
  { id: "knowledge", label: "Knowledge" },
  { id: "documents", label: "Documents" },
  { id: "search", label: "Search" },
  { id: "ai", label: "AI" },
  { id: "automation", label: "Automation" },
  { id: "integrations", label: "Integrations" },
  { id: "notifications", label: "Notifications" },
];

export const PLACEHOLDER_TEXT = "Coming in a later milestone";
