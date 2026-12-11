import { owners, type Workspace } from './model';

const [maya, david, elena] = owners;

export function createSampleWorkspace(): Workspace {
  return {
    people: [
      { id: 'clara', name: 'Clara Lindqvist', role: 'Product Lead', company: 'Kestrel Systems', email: 'clara@kestrel.example.test', owner: maya,
        summary: 'Clara is leading Kestrel’s CRM migration from spreadsheets. She prefers concise technical notes and needs webhook documentation before her engineering sprint starts Monday.' },
      { id: 'marcus', name: 'Marcus Vance', role: 'Operations Director', company: 'Bramwell Logistics', email: 'marcus@bramwell.example.test', owner: maya },
      { id: 'elena', name: 'Elena Rostova', role: 'Managing Editor', company: 'Veridian Press', email: 'elena@veridian.example.test', owner: maya },
      { id: 'priya', name: 'Dr. Priya Nair', role: 'VP of Clinical Operations', company: 'Harborline Bio', email: 'priya@harborline.example.test', owner: david },
      { id: 'mateo', name: 'Mateo Solis', role: 'Principal Architect', company: 'Solis Architecture', email: 'mateo@solis.example.test', owner: elena },
      { id: 'jonas', name: 'Jonas Lindholm', role: 'Head of Fleet', company: 'Northbound Freight', email: 'jonas@northbound.example.test', owner: david },
      { id: 'claire', name: 'Claire Bennett', role: 'Managing Partner', company: 'Alder & Co', email: 'claire@alder.example.test', owner: maya },
      { id: 'tariq', name: 'Tariq Al-Mansoor', role: 'Head of Research', company: 'Harborline Bio', email: 'tariq@harborline.example.test', owner: maya },
      { id: 'mei', name: 'Mei-Ling Zhou', role: 'Principal', company: 'Solis Architecture', email: 'meiling@solis.example.test', owner: maya },
    ],
    followUps: [
      { id: 'integration', personId: 'clara', title: 'Send integration notes', due: '2026-12-10', owner: maya, done: false },
      { id: 'renewal', personId: 'marcus', title: 'Confirm Q1 renewal timeline', due: '2026-12-11', owner: maya, done: false },
      { id: 'api', personId: 'elena', title: 'Share updated API rate limits', due: '2026-12-11', owner: maya, done: false },
      { id: 'onboarding', personId: 'tariq', title: 'Schedule technical onboarding call', due: '2026-12-11', owner: maya, done: false },
      { id: 'studio', personId: 'mei', title: 'Review studio space proposal', due: '2026-12-14', owner: maya, done: false },
      { id: 'contract', personId: 'claire', title: 'Check contract handoff', due: '2026-12-17', owner: maya, done: false },
      { id: 'scope', personId: 'priya', title: 'Confirm security scope', due: '2026-12-12', owner: david, done: false },
      { id: 'billing', personId: 'mateo', title: 'Confirm billing terms', due: '2026-12-14', owner: elena, done: false },
      { id: 'audit', personId: 'jonas', title: 'Audit CSV export', due: '2026-12-15', owner: david, done: false },
    ],
    activities: [
      { id: 'preference', personId: 'clara', kind: 'Note', date: '2026-12-09', author: maya, text: 'Prefers concise technical notes over long slide decks. Needs webhook documentation before Monday.' },
      { id: 'discovery', personId: 'clara', kind: 'Call', date: '2026-12-09', author: maya, text: 'Confirmed an 18-seat rollout for Q1. Clara asked for sample payload schemas and SSO setup steps.' },
      { id: 'introduction', personId: 'clara', kind: 'Note', date: '2026-12-04', author: david, text: 'Introduced Clara to Maya for Q1 implementation planning.' },
      { id: 'renewal-note', personId: 'marcus', kind: 'Note', date: '2026-12-08', author: maya, text: 'Sent the updated renewal summary and requested a timeline.' },
    ],
    deals: [
      { id: 'fleet', personId: 'marcus', title: 'Fleet portal rollout', amount: 18000, owner: maya, stage: 'Qualified', next: 'Schedule intro call', due: '2026-12-17' },
      { id: 'archive', personId: 'elena', title: 'Editorial archive sync', amount: 12500, owner: david, stage: 'Qualified', next: 'Share API overview', due: '2026-12-11' },
      { id: 'compliance', personId: 'priya', title: 'Lab compliance workspace', amount: 12000, owner: elena, stage: 'Qualified', next: 'Confirm security scope', due: '2026-12-12', followUpId: 'scope' },
      { id: 'seats', personId: 'mateo', title: 'Studio seat expansion', amount: 28000, owner: maya, stage: 'Discovery', next: 'Review team workflows', due: '2026-12-12' },
      { id: 'dispatch', personId: 'jonas', title: 'Dispatch CRM migration', amount: 22000, owner: david, stage: 'Discovery', next: 'Audit CSV export', due: '2026-12-15', followUpId: 'audit' },
      { id: 'partner', personId: 'claire', title: 'Partner intake hub', amount: 18000, owner: elena, stage: 'Discovery', next: 'Demo custom fields', due: '2026-12-15' },
      { id: 'kestrel', personId: 'clara', title: 'Kestrel onboarding', amount: 24000, owner: maya, stage: 'Proposal', next: 'Send integration notes', due: '2026-12-10', followUpId: 'integration' },
      { id: 'retainer', personId: 'marcus', title: 'Annual retainer', amount: 35000, owner: david, stage: 'Proposal', next: 'Follow up on pricing', due: '2026-12-17' },
      { id: 'enterprise', personId: 'priya', title: 'Enterprise workspace', amount: 52000, owner: maya, stage: 'Negotiation', next: 'Finalize MSA redlines', due: '2026-12-12' },
      { id: 'office', personId: 'mateo', title: 'Multi-office rollout', amount: 32000, owner: elena, stage: 'Negotiation', next: 'Confirm billing terms', due: '2026-12-14', followUpId: 'billing' },
    ],
  };
}
