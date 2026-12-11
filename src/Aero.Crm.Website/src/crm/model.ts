export const owners = ['Maya Chen', 'David Okafor', 'Elena Rostova'] as const;
export const sampleOwner = owners[0];
export type Owner = string;
export type Member = { id: string; name: string };

export const stages = ['Qualified', 'Discovery', 'Proposal', 'Negotiation', 'Won', 'Lost'] as const;
export type Stage = typeof stages[number];

export type Person = { id: string; name: string; role: string; company: string; email: string; owner: Owner; summary?: string };
export type FollowUp = { id: string; personId: string; title: string; due: string; owner: Owner; done: boolean };
export type Activity = { id: string; personId: string; kind: 'Note' | 'Call'; text: string; date: string; author: Owner };
export type Deal = { id: string; personId: string; title: string; amount: number; owner: Owner; stage: Stage; next: string; due: string; followUpId?: string };
export type Workspace = { people: Person[]; followUps: FollowUp[]; activities: Activity[]; deals: Deal[] };

export const workspaceBase = import.meta.env.BASE_URL.replace(/\/$/, '');
export const connected = workspaceBase === '/crm';
export const workspacePath = (path: string) => workspaceBase + path;
const localNow = new Date();
const localDay = new Date(localNow.getTime() - localNow.getTimezoneOffset() * 60_000).toISOString().slice(0, 10);
export const demoDay = connected ? localDay : '2026-12-11';
const shortDate = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
export const displayDate = (day: string) => shortDate.format(new Date(day + 'T00:00:00Z'));
export const dueClass = (day: string) => day < demoDay ? 'overdue' : day === demoDay ? 'due-today' : 'upcoming';
export const dueLabel = (day: string) => day < demoDay ? 'Overdue · ' + displayDate(day) : day === demoDay ? 'Today' : displayDate(day);
const amountFormatter = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', minimumFractionDigits: 0, maximumFractionDigits: 2 });
export const currency = (amount: number) => amountFormatter.format(amount);
