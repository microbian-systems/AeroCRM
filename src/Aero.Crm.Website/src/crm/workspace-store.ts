import { connected, owners as seedOwners, sampleOwner, workspacePath, type Deal, type Member, type Person, type Workspace } from './model';
import { createSampleWorkspace } from './sample';

const key = 'aerocrm.preview.workspace.v1';

function readWorkspace() {
  try {
    const serialized = localStorage.getItem(key);
    if (serialized) {
      const value = JSON.parse(serialized);
      if (value && ['people', 'followUps', 'activities', 'deals'].every(name => Array.isArray(value[name]))) {
        return value as ReturnType<typeof createSampleWorkspace>;
      }
    }
  } catch {
    // A blocked or invalid browser store starts a fresh sample workspace.
  }
  return createSampleWorkspace();
}

export const workspace: Workspace = connected
  ? { people: [], followUps: [], activities: [], deals: [] }
  : readWorkspace();

export let members: Member[] = connected ? [] : seedOwners.map(name => ({ id: name, name }));
export let currentOwner: string = connected ? '' : sampleOwner;
export const ownerName = (id: string) => members.find(member => member.id === id)?.name ?? 'Former member';
let csrfToken = '';
let csrfHeader = '';
let feedbackTimer: ReturnType<typeof setTimeout> | undefined;

export function save(message: string) {
  try {
    localStorage.setItem(key, JSON.stringify(workspace));
  } catch {
    message += ' This browser could not save the change after reload.';
  }
  publishChange(message);
}

function notify(message: string) {
  const status = document.querySelector('[data-feedback]');
  if (status) {
    clearTimeout(feedbackTimer);
    status.textContent = message;
    feedbackTimer = setTimeout(() => { status.textContent = ''; }, 5000);
  }
}

function publishChange(message: string) {
  document.dispatchEvent(new Event('crm:change'));
  notify(message);
}

type WorkspaceResponse = Workspace & {
  name: string;
  owners: Member[];
  currentOwner: string;
  csrfToken: string;
  csrfHeader: string;
};

async function responseError(response: Response) {
  if (response.status === 401) {
    location.replace(workspacePath('/sign-in'));
    return 'Sign in to continue.';
  }
  if (response.status === 403) return 'You do not have access to this workspace.';
  const problem = await response.json().catch(() => null) as { message?: string } | null;
  return problem?.message || 'The workspace request failed. Try again.';
}

async function readConnectedWorkspace() {
  const response = await fetch(workspacePath('/api/workspace'), { credentials: 'same-origin', cache: 'no-store' });
  if (!response.ok) throw new Error(await responseError(response));
  const data: WorkspaceResponse = await response.json();
  workspace.people = data.people;
  workspace.followUps = data.followUps;
  workspace.activities = data.activities;
  workspace.deals = data.deals;
  members = data.owners;
  currentOwner = data.currentOwner;
  csrfToken = data.csrfToken;
  csrfHeader = data.csrfHeader;

  document.querySelector('[data-workspace-name]')!.textContent = data.name;
  const name = ownerName(currentOwner);
  document.querySelector('[data-member-name]')!.textContent = name;
  const initials = name.split(/\s+/).slice(0, 2).map(part => [...part][0]).join('').toUpperCase();
  for (const avatar of document.querySelectorAll('[data-member-initials]')) avatar.textContent = initials;
  for (const select of document.querySelectorAll<HTMLSelectElement>('[data-member-filter]')) {
    const previous = select.value;
    select.replaceChildren(select.options[0], ...members.map(member => new Option(member.name, member.id)));
    if (members.some(member => member.id === previous)) select.value = previous;
  }
}

async function connect() {
  try {
    await readConnectedWorkspace();
    document.querySelector<HTMLElement>('[data-workspace-content]')!.hidden = false;
    document.querySelector<HTMLElement>('[data-workspace-loading]')!.hidden = true;
    document.dispatchEvent(new Event('crm:change'));
  } catch (error) {
    document.querySelector('[data-workspace-loading]')!.textContent =
      error instanceof Error ? error.message : 'Could not load your workspace.';
  }
}

if (connected) void connect();

export async function commit(
  endpoint: string,
  payload: object,
  previewChange: () => string | void,
  message: string,
  onCommitted?: (id?: string) => void,
) {
  if (!connected) {
    const id = previewChange();
    onCommitted?.(id || undefined);
    save(message);
    return true;
  }
  let committed = false;
  try {
    const response = await fetch(workspacePath('/api/' + endpoint), {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', [csrfHeader]: csrfToken },
      body: JSON.stringify(payload),
    });
    if (!response.ok) throw new Error(await responseError(response));
    committed = true;
    const id = response.status === 201 ? (await response.json() as { id: string }).id : undefined;
    await readConnectedWorkspace();
    onCommitted?.(id);
    publishChange(message);
    return true;
  } catch (error) {
    if (committed) {
      notify('The change was saved. Reload the workspace to see it.');
      return true;
    }
    notify(error instanceof TypeError ? 'Could not confirm the save. Reload the workspace before trying again.'
      : error instanceof Error ? error.message : 'Could not save the change.');
    return false;
  }
}

export async function signOut() {
  try {
    const response = await fetch('/api/v1/member/logout', {
      method: 'POST', credentials: 'same-origin', headers: { [csrfHeader]: csrfToken },
    });
    if (!response.ok) throw new Error(await responseError(response));
    location.replace(workspacePath('/sign-in'));
  } catch {
    notify('Could not confirm sign-out. Try again.');
  }
}

export const findPerson = (id: string) => workspace.people.find(person => person.id === id);
export const nextFollowUp = (id: string) => workspace.followUps.filter(task => task.personId === id && !task.done)
  .sort((left, right) => left.due.localeCompare(right.due))[0];
export const personActivities = (id: string) => workspace.activities.filter(activity => activity.personId === id)
  .sort((left, right) => right.date.localeCompare(left.date));
export const peopleSearchText = (person: Person) => [person.name, person.company, person.email].join(' ').toLowerCase();
export const dealNextStep = (deal: Deal) => {
  const linked = workspace.followUps.find(task => task.id === deal.followUpId);
  return linked?.done ? { next: 'Follow-up completed', due: '' } : { next: deal.next, due: deal.due };
};
