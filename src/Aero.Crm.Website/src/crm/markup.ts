import { dueClass, dueLabel, workspacePath } from './model';

const entities = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
export const escapeHtml = (value: string) => value.replace(/[&<>"']/g, character => entities[character as keyof typeof entities]);
export const dueBadge = (day: string) => `<span class="due-badge ${dueClass(day)}">${dueLabel(day)}</span>`;
export const hrefFor = (page: 'people' | 'pipeline', key: 'contact' | 'company' | 'deal', value: string) =>
  workspacePath(`/${page}/?${key}=${encodeURIComponent(value)}`);
