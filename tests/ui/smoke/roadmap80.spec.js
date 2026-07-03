import { expect, test } from '@playwright/test';

const apiUrl = process.env.ROADMAP80_API_URL ?? 'http://localhost:5000';
const userId = '11111111-1111-1111-1111-111111111111';

test.describe.serial('Roadmap80 UI smoke', () => {
  test('log meal from chat, confirm, edit calories, and delete from Recent', async ({ page }) => {
    const calories = uniqueMealCalories();
    const editedCalories = calories + 300;
    const mealMessage = `Lunch ${calories} kcal chicken bowl`;

    await openChat(page);
    await sendChat(page, mealMessage);

    const proposal = proposalByTool(page, 'log_meal').first();
    await expect(proposal).toBeVisible();
    await proposal.getByTestId('proposal-confirm').click();
    await expect(proposal).toHaveCount(0);

    await openRecent(page);
    const mealEntry = recentEntryContaining(page, `${calories} kcal`);
    await expect(mealEntry).toBeVisible();

    page.once('dialog', dialog => dialog.accept(String(editedCalories)));
    await mealEntry.getByTestId('entry-edit').click();
    await expect(recentEntryContaining(page, `${editedCalories} kcal`)).toBeVisible();

    page.once('dialog', dialog => dialog.accept());
    await recentEntryContaining(page, `${editedCalories} kcal`).getByTestId('entry-delete').click();
    await expect(recentEntryContaining(page, `${editedCalories} kcal`)).toHaveCount(0);
  });

  test('log weight from chat, confirm, and appears in Recent', async ({ page }) => {
    const weightKg = uniqueWeightKg();

    await openChat(page);
    await sendChat(page, `Weight ${weightKg} kg`);

    const proposal = proposalByTool(page, 'log_weight').first();
    await expect(proposal).toBeVisible();
    await proposal.getByTestId('proposal-confirm').click();
    await expect(proposal).toHaveCount(0);

    await openRecent(page);
    const weightEntry = recentEntryContaining(page, `Weight ${weightKg} kg`);
    await expect(weightEntry).toBeVisible();

    page.once('dialog', dialog => dialog.accept());
    await weightEntry.getByTestId('entry-delete').click();
    await expect(recentEntryContaining(page, `Weight ${weightKg} kg`)).toHaveCount(0);
  });

  test('pending proposal survives reload', async ({ page }) => {
    const marker = uniqueMarker('pending');
    const mealMessage = `Dinner 777 kcal ${marker}`;

    await openChat(page);
    await sendChat(page, mealMessage);

    const proposal = proposalContaining(page, marker);
    await expect(proposal).toBeVisible();

    await page.reload();
    await expect(page.getByTestId('tab-chat')).toBeVisible();
    const reloadedProposal = proposalContaining(page, marker);
    await expect(reloadedProposal).toBeVisible();
    await page.waitForTimeout(500);

    await reloadedProposal.getByTestId('proposal-reject').click();
    await expect(proposalContaining(page, marker)).toHaveCount(0);
  });
});

test.beforeEach(async ({ request }) => {
  await expectDevStack(request);
});

async function expectDevStack(request) {
  const webResponse = await request.get('/');
  expect(webResponse.ok()).toBeTruthy();

  const apiResponse = await request.get(`${apiUrl}/api/entries/recent?limit=1`);
  expect(apiResponse.ok()).toBeTruthy();
}

async function openChat(page) {
  await page.goto('/');
  await expect(page.getByTestId('tab-chat')).toBeVisible();
  await page.getByTestId('tab-chat').click();
  await expect(page.getByTestId('chat-input')).toBeVisible();
  await page.waitForTimeout(500);
}

async function openRecent(page) {
  await page.getByTestId('tab-recent').click();
  await expect(page.getByTestId('recent-list').or(page.getByText('No committed entries yet.'))).toBeVisible();
}

async function sendChat(page, message) {
  const input = page.getByTestId('chat-input');
  const send = page.getByTestId('chat-send');
  await input.click();
  await input.fill('');
  await input.pressSequentially(message);
  await expect(send).toBeEnabled();
  await send.click();
}

function proposalContaining(page, text) {
  return page.getByTestId('proposal-card').filter({ hasText: text }).first();
}

function proposalByTool(page, toolName) {
  return page.locator(`[data-testid="proposal-card"][data-tool-name="${toolName}"]`);
}

function recentEntryContaining(page, text) {
  return page.getByTestId('recent-entry').filter({ hasText: text }).first();
}

function uniqueMarker(prefix) {
  return `pw-${prefix}-${Date.now()}-${Math.floor(Math.random() * 1000)}`;
}

function uniqueWeightKg() {
  const fraction = Math.floor(Math.random() * 80) + 10;
  return `93.${fraction}`;
}

function uniqueMealCalories() {
  return Math.floor(Math.random() * 300) + 601;
}
