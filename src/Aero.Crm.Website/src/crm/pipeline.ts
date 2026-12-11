import { currency, stages, type Deal, type Stage } from './model';
import { commit, dealNextStep, findPerson, ownerName, workspace } from './workspace-store';
import { dueBadge, escapeHtml, hrefFor } from './markup';

const page = document.querySelector<HTMLElement>('[data-pipeline-page]')!;
const content = page.querySelector<HTMLElement>('[data-pipeline-results]')!;
const summary = page.querySelector<HTMLElement>('[data-pipeline-summary]')!;
const empty = page.querySelector<HTMLElement>('[data-pipeline-empty]')!;
const ownerFilter = page.querySelector<HTMLSelectElement>('[data-pipeline-owner]')!;
const stageFilter = page.querySelector<HTMLSelectElement>('[data-pipeline-stage]')!;
const statusFilter = page.querySelector<HTMLSelectElement>('[data-pipeline-status]')!;
const linkId = new URLSearchParams(location.search).get('deal');
const linkedDeal = workspace.deals.find(deal => deal.id === linkId);
const isOpen = (deal: Deal) => deal.stage !== 'Won' && deal.stage !== 'Lost';
if (linkedDeal && !isOpen(linkedDeal)) statusFilter.value = linkedDeal.stage;

let view = 'board';

const total = (deals: Deal[]) => currency(deals.reduce((sum, deal) => sum + deal.amount, 0));
const describe = (deals: Deal[]) => deals.length + (deals.length === 1 ? ' deal' : ' deals');

function moveSelect(deal: Deal) {
  return `<select class="move-select" aria-label="Move ${escapeHtml(deal.title)}" data-move="${escapeHtml(deal.id)}">
    <option value="">Move</option>
    ${stages.filter(stage => stage !== deal.stage).map(stage => `<option>${stage}</option>`).join('')}
  </select>`;
}

function contactLink(deal: Deal) {
  const person = findPerson(deal.personId);
  return person ? `<a class="deal-person" href="${hrefFor('people', 'contact', person.id)}">
    ${escapeHtml(person.company)} · ${escapeHtml(person.name)}</a>` : '<span class="muted">No linked contact</span>';
}

function dealCard(deal: Deal) {
  const action = dealNextStep(deal);
  return `<article id="deal-${escapeHtml(deal.id)}" class="deal-card${linkId === deal.id ? ' linked-card' : ''}">
    <div class="deal-card-head"><h3>${escapeHtml(deal.title)}</h3>${moveSelect(deal)}</div>
    ${contactLink(deal)}
    <div class="deal-value"><strong>${currency(deal.amount)}</strong><span>${escapeHtml(ownerName(deal.owner))}</span></div>
    <div class="deal-next"><strong>${escapeHtml(action.next)}</strong>${action.due ? dueBadge(action.due) : ''}</div>
  </article>`;
}

function renderList(deals: Deal[]) {
  return `<div class="table-wrap pipeline-list" tabindex="0" role="region" aria-label="Scrollable opportunities table">
    <table><caption class="sr-only">Filtered opportunities</caption><thead><tr>
      <th scope="col">Opportunity</th><th scope="col">Stage</th><th scope="col">Amount</th><th scope="col">Owner</th>
      <th scope="col">Next step</th><th scope="col">Change stage</th></tr></thead>
    <tbody>${deals.map(deal => {
      const action = dealNextStep(deal);
      return `<tr${linkId === deal.id ? ' class="selected"' : ''}>
        <th scope="row"><strong>${escapeHtml(deal.title)}</strong>${contactLink(deal)}</th>
        <td>${deal.stage}</td><td>${currency(deal.amount)}</td><td>${escapeHtml(ownerName(deal.owner))}</td>
        <td><span class="list-next">${escapeHtml(action.next)}</span>${action.due ? dueBadge(action.due) : ''}</td><td>${moveSelect(deal)}</td></tr>`;
    }).join('')}</tbody></table>
  </div>`;
}

function visibleStages(): readonly Stage[] {
  if (statusFilter.value === 'open') return stages.slice(0, 4);
  if (statusFilter.value === 'Won' || statusFilter.value === 'Lost') return [statusFilter.value];
  return stages;
}

function render() {
  const lanes = visibleStages().filter(stage => !stageFilter.value || stage === stageFilter.value);
  const deals = workspace.deals.filter(deal => lanes.includes(deal.stage) &&
    (!ownerFilter.value || deal.owner === ownerFilter.value));
  summary.textContent = total(deals) + (statusFilter.value === 'open' ? ' open across ' : ' across ') + describe(deals);
  empty.hidden = deals.length > 0;
  for (const button of page.querySelectorAll<HTMLButtonElement>('[data-pipeline-view]')) {
    button.setAttribute('aria-pressed', String(button.dataset.pipelineView === view));
  }
  if (!deals.length) {
    content.replaceChildren();
    return;
  }

  content.innerHTML = view === 'list' ? renderList(deals) : `<div class="pipeline-board" tabindex="0" role="region" aria-label="Scrollable opportunity board">
    ${lanes.map(stage => {
      const column = deals.filter(deal => deal.stage === stage);
      return `<section class="pipeline-lane" aria-label="${stage} stage">
        <header class="lane-heading"><h2>${stage}</h2><span>${total(column)} · ${describe(column)}</span></header>
        ${column.length ? column.map(dealCard).join('') : '<p class="lane-empty">No opportunities</p>'}
      </section>`;
    }).join('')}
  </div>`;
}

function syncStageOptions() {
  const allowed = visibleStages();
  for (const option of stageFilter.options) option.disabled = Boolean(option.value) && !allowed.includes(option.value as Stage);
  if (stageFilter.selectedOptions[0]?.disabled) stageFilter.value = '';
}

page.addEventListener('click', event => {
  const button = (event.target as Element).closest<HTMLButtonElement>('[data-pipeline-view]');
  if (button?.dataset.pipelineView) {
    view = button.dataset.pipelineView;
    render();
  }
});
page.addEventListener('change', async event => {
  const select = event.target;
  if (!(select instanceof HTMLSelectElement)) return;
  if (select === statusFilter) syncStageOptions();
  if (select.dataset.move) {
    const deal = workspace.deals.find(item => item.id === select.dataset.move);
    const stage = stages.find(value => value === select.value);
    if (deal && stage) {
      select.disabled = true;
      const saved = await commit('opportunities/' + encodeURIComponent(deal.id) + '/stage', { stage }, () => {
        deal.stage = stage;
      }, deal.title + ' moved to ' + stage + '.');
      if (!saved) select.value = '';
      select.disabled = false;
      (content.querySelector<HTMLSelectElement>(`[data-move="${CSS.escape(deal.id)}"]`) ?? statusFilter).focus();
    }
  } else {
    render();
  }
});
document.addEventListener('crm:change', render);
syncStageOptions();
render();

if (linkedDeal) document.getElementById('deal-' + linkedDeal.id)?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
