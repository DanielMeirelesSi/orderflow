import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, expect, it, vi } from 'vitest';
import App from './App';

const product = {
  id: '7a4529a0-e984-4cbb-910e-650c70a14bb1',
  sku: 'KEY-1',
  name: 'Keyboard',
  price: 199.9,
};
const page = (items = [product], current = 1, total = items.length) => ({
  items,
  page: current,
  pageSize: 20,
  totalCount: total,
});
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });

beforeEach(() => {
  vi.stubGlobal(
    'fetch',
    vi.fn(async () => json(page([]))),
  );
});

it('shows loading while the initial HTTP request is pending', () => {
  vi.stubGlobal('fetch', () => new Promise(() => {}));
  render(<App />);
  expect(screen.getByRole('status')).toHaveTextContent('Loading products');
});

it('shows an empty catalog', async () => {
  render(<App />);
  expect(await screen.findByText('No products yet.')).toBeInTheDocument();
});

it('renders products and BRL prices', async () => {
  vi.stubGlobal('fetch', async () => json(page()));
  render(<App />);
  expect(await screen.findByText('Keyboard')).toBeInTheDocument();
  expect(screen.getByText('KEY-1')).toBeInTheDocument();
  expect(screen.getByText(/199,90/)).toBeInTheDocument();
});

async function fillForm() {
  const user = userEvent.setup();
  await user.type(screen.getByLabelText('SKU'), 'KEY-1');
  await user.type(screen.getByLabelText('Name'), 'Keyboard');
  await user.type(screen.getByLabelText('Price (BRL)'), '199.90');
  return user;
}

it('submits a numeric price and displays the persisted product', async () => {
  let created = false;
  vi.stubGlobal('fetch', async (_url: string, init?: RequestInit) => {
    if (init?.method === 'POST') {
      const body = JSON.parse(String(init.body));
      if (
        body.sku !== 'KEY-1' ||
        body.name !== 'Keyboard' ||
        body.price !== 199.9
      )
        return json({}, 400);
      created = true;
      return json(product, 201);
    }
    return json(page(created ? [product] : []));
  });
  render(<App />);
  await screen.findByText('No products yet.');
  const user = await fillForm();
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  expect(await screen.findByText('Keyboard')).toBeInTheDocument();
  expect(screen.getByLabelText('SKU')).toHaveValue('');
});

it('shows duplicate-SKU feedback and preserves the form', async () => {
  vi.stubGlobal('fetch', async (_url: string, init?: RequestInit) =>
    init?.method === 'POST'
      ? json({ title: 'SKU already exists.' }, 409)
      : json(page([])),
  );
  render(<App />);
  const user = await fillForm();
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'SKU already exists',
  );
  expect(screen.getByLabelText('SKU')).toHaveValue('KEY-1');
});

it('shows server field-validation feedback', async () => {
  vi.stubGlobal('fetch', async (_url: string, init?: RequestInit) =>
    init?.method === 'POST'
      ? json({ errors: { price: ['Price has too many decimal places.'] } }, 400)
      : json(page([])),
  );
  render(<App />);
  const user = await fillForm();
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Price has too many decimal places.',
  );
});

it.each(['network', 'invalid-json', 'unexpected-shape'])(
  'handles %s errors and recovers on retry',
  async (kind) => {
    let failed = true;
    vi.stubGlobal('fetch', async () => {
      if (!failed) return json(page());
      if (kind === 'network') throw new TypeError('network unavailable');
      return kind === 'invalid-json'
        ? new Response('broken JSON')
        : json({ items: null });
    });
    render(<App />);
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Unable to load products',
    );
    failed = false;
    await userEvent.click(screen.getByRole('button', { name: 'Retry' }));
    expect(await screen.findByText('Keyboard')).toBeInTheDocument();
  },
);

it('prevents another submission while a create request is pending', async () => {
  vi.stubGlobal('fetch', (_url: string, init?: RequestInit) =>
    init?.method === 'POST'
      ? new Promise(() => {})
      : Promise.resolve(json(page([]))),
  );
  render(<App />);
  const user = await fillForm();
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  await waitFor(() =>
    expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled(),
  );
});

it('preserves form input and permits retry after a failed submission', async () => {
  let failed = true;
  vi.stubGlobal('fetch', async (_url: string, init?: RequestInit) => {
    if (init?.method === 'POST') {
      if (failed) throw new TypeError('network unavailable');
      return json(product, 201);
    }
    return json(page([]));
  });
  render(<App />);
  const user = await fillForm();
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Unable to save product',
  );
  expect(screen.getByLabelText('Name')).toHaveValue('Keyboard');
  failed = false;
  await user.click(screen.getByRole('button', { name: 'Add product' }));
  await waitFor(() => expect(screen.getByLabelText('Name')).toHaveValue(''));
});

it('pages through the catalog', async () => {
  vi.stubGlobal('fetch', async (url: string) =>
    json(
      url.includes('page=2')
        ? page([{ ...product, name: 'Mouse' }], 2, 21)
        : page([product], 1, 21),
    ),
  );
  render(<App />);
  await screen.findByText('Keyboard');
  fireEvent.click(screen.getByRole('button', { name: 'Next' }));
  expect(await screen.findByText('Mouse')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled();
});
