export interface NavLink {
  /** Used in test ids: `nav-<item id>-<id>`. */
  id: string;
  label: string;
  link: string;
}

export interface NavItem {
  /** Used in test ids: `nav-<id>`. */
  id: string;
  label: string;
  /** The path data of a 24 by 24 outline icon. */
  icon: string;
  /** Where the item leads, if it is not a dropdown. */
  link?: string;
  /** The links in the item's dropdown. */
  children?: NavLink[];
}

export const mainItems: NavItem[] = [
  {
    id: 'dashboard',
    label: 'Dashboard',
    icon: 'M4 18a9 9 0 1 1 16 0M12 14l4-5M4 18h16',
    link: '/app',
  },
  {
    id: 'datasets',
    label: 'Datasets',
    icon: 'M4 5h16v14H4zM4 10h16M4 14.5h16M10 10v9',
    link: '/app/datasets',
  },
  {
    id: 'submissions',
    label: 'Submissions',
    icon: 'M12 15V4M8 8l4-4 4 4M4 14v6h16v-6',
    children: [{ id: 'pending', label: 'Pending', link: '/app/submissions/pending' }],
  },
];

/** Shown to admins only. */
export const adminItems: NavItem[] = [
  {
    id: 'organizations',
    label: 'Organizations',
    icon: 'M5 20V4h9v16M14 9h5v11M3 20h18M8 8h3M8 12h3M8 16h3',
    children: [
      { id: 'reports', label: 'Reports', link: '/app/organizations/reports' },
      { id: 'settings', label: 'Settings', link: '/app/organizations/settings' },
      { id: 'users', label: 'Users', link: '/app/organizations/users' },
      {
        id: 'user-activity-log',
        label: 'User activity log',
        link: '/app/organizations/user-activity-log',
      },
      { id: 'groups', label: 'Groups', link: '/app/organizations/groups' },
    ],
  },
  {
    id: 'integrations',
    label: 'Integrations',
    icon: 'M9 3v5M15 3v5M6 8h12v3a6 6 0 0 1-12 0zM12 17v4',
    children: [
      { id: 'connectors', label: 'Connectors', link: '/app/integrations/connectors' },
      { id: 'targets', label: 'Targets', link: '/app/integrations/targets' },
      {
        id: 'activity-log',
        label: 'Integration activity log',
        link: '/app/integrations/activity-log',
      },
    ],
  },
  {
    id: 'elements',
    label: 'Elements',
    icon: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM17 14v6M14 17h6',
    children: [
      { id: 'field-sets', label: 'Field sets', link: '/app/elements/field-sets' },
      { id: 'patterns', label: 'Patterns', link: '/app/elements/patterns' },
      { id: 'lists', label: 'Lists', link: '/app/elements/lists' },
      { id: 'powered-lists', label: 'Powered lists', link: '/app/elements/powered-lists' },
    ],
  },
  {
    id: 'structures',
    label: 'Structures',
    icon: 'M9 3h6v5H9zM3 16h6v5H3zM15 16h6v5h-6zM12 8v4M6 16v-4h12v4',
    children: [
      { id: 'folders', label: 'Folders', link: '/app/structures/folders' },
      { id: 'templates', label: 'Templates', link: '/app/structures/templates' },
      { id: 'views', label: 'Views', link: '/app/structures/views' },
    ],
  },
];
