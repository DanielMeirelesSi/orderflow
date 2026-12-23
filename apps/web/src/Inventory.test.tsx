import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, expect, it, vi } from 'vitest';
import App from './App';

const product = {
  id: '7a4529a0-e984-4cbb-910e-650c70a14bb1',
  sku: 'KEY-1',
  name: 'Keyboard',
  price: 199.9,
};
const reservation = {
  id: '7706bc71-8138-49c5-8b4a-0a228600aaca',
  productId: product.id,
  quantity: 2,
  status: 'active',
  createdAt: '2026-12-03T12:00:00Z',
};
const movement = {
  id: 'a4da9d25-2f8c-48f1-b245-10b6ac3beca1',
  productId: product.id,
  reservationId: null,
  kind: 'receipt',
  quantity: 5,
  physicalDelta: 5,
  reservedDelta: 0,
  createdAt: '2026-12-03T12:00:00Z',
};
const stock = { productId: product.id, physical: 5, reserved: 2, available: 3 };
const json = (value: unknown, status = 200) =>
  new Response(JSON.stringify(value), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
const page = (items: unknown[], current = 1, count = items.length) => ({
  items,
  page: current,
  pageSize: 20,
  totalCount: count,
});
type Handler = (url: string, init?: RequestInit) => Promise<Response>;

function setup(override?: Handler) {
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string, init?: RequestInit) => {
      if (init?.method === 'POST' && override) return override(url, init);
      if (url.startsWith('/api/products')) return json(page([product]));
      if (override) return override(url, init);
      if (url.includes('/reservations?')) return json(page([reservation]));
      if (url.includes('/movements?')) return json(page([movement]));
      return json(stock);
    }),
  );
}

beforeEach(() => {
  sessionStorage.clear();
  setup();
});

async function open() {
  render(<App />);
  await userEvent.click(
    await screen.findByRole('button', { name: 'Stock for KEY-1' }),
  );
  return screen.findByRole('region', { name: 'Inventory' });
}

it('opens inventory with physical, reserved, available and persisted histories', async () => {
  const panel = await open();
  expect(await within(panel).findByText('Physical: 5')).toBeInTheDocument();
  expect(within(panel).getByText('Reserved: 2')).toBeInTheDocument();
  expect(within(panel).getByText('Available: 3')).toBeInTheDocument();
  expect(
    within(panel).getByRole('button', {
      name: `Confirm reservation ${reservation.id}`,
    }),
  ).toBeEnabled();
  expect(within(panel).getByText('receipt')).toBeInTheDocument();
});

it('receives integer units with an idempotency key and refreshes the balance', async () => {
  let received = false;
  setup(async (url, init) => {
    if (init?.method === 'POST') {
      expect(url).toBe(`/api/inventory/products/${product.id}/receipts`);
      expect(JSON.parse(String(init.body))).toEqual({ quantity: 4 });
      expect(new Headers(init.headers).get('Idempotency-Key')).toMatch(
        /^[\w.:-]{1,128}$/,
      );
      received = true;
      return json({ ...stock, physical: 9, available: 7 });
    }
    if (url.includes('/reservations?')) return json(page([]));
    if (url.includes('/movements?')) return json(page([movement]));
    return json(received ? { ...stock, physical: 9, available: 7 } : stock);
  });
  const panel = await open();
  await within(panel).findByText('Physical: 5');
  fireEvent.change(screen.getByLabelText('Receive quantity'), {
    target: { value: '4' },
  });
  await userEvent.click(screen.getByRole('button', { name: 'Receive stock' }));
  expect(await screen.findByText('Physical: 9')).toBeInTheDocument();
  expect(screen.getByText('Stock received.')).toBeInTheDocument();
});

it('creates a reservation and refreshes its persisted state', async () => {
  let created = false;
  setup(async (url, init) => {
    if (init?.method === 'POST') {
      expect(url).toBe('/api/inventory/reservations');
      expect(JSON.parse(String(init.body))).toEqual({
        productId: product.id,
        quantity: 2,
      });
      created = true;
      return json(reservation, 201);
    }
    if (url.includes('/reservations?'))
      return json(page(created ? [reservation] : []));
    if (url.includes('/movements?')) return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('No reservations.');
  fireEvent.change(screen.getByLabelText('Reserve quantity'), {
    target: { value: '2' },
  });
  await userEvent.click(screen.getByRole('button', { name: 'Reserve units' }));
  expect(
    await screen.findByRole('button', {
      name: `Cancel reservation ${reservation.id}`,
    }),
  ).toBeEnabled();
  expect(screen.getByText('Reservation created.')).toBeInTheDocument();
});

it.each(['confirm', 'cancel'])(
  'performs %s and removes actions for the terminal reservation',
  async (action) => {
    let state = 'active';
    setup(async (url, init) => {
      if (init?.method === 'POST') {
        expect(url).toBe(
          `/api/inventory/reservations/${reservation.id}/${action}`,
        );
        state = action === 'confirm' ? 'confirmed' : 'cancelled';
        return json({ ...reservation, status: state });
      }
      if (url.includes('/reservations?'))
        return json(page([{ ...reservation, status: state }]));
      if (url.includes('/movements?')) return json(page([]));
      return json(stock);
    });
    await open();
    await userEvent.click(
      await screen.findByRole('button', {
        name: `${action === 'confirm' ? 'Confirm' : 'Cancel'} reservation ${reservation.id}`,
      }),
    );
    expect(
      await screen.findByText(action === 'confirm' ? 'confirmed' : 'cancelled'),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('button', {
        name: `Confirm reservation ${reservation.id}`,
      }),
    ).not.toBeInTheDocument();
  },
);

it('retains the same command and key after an uncertain network outcome, including panel remount', async () => {
  const keys: (string | null)[] = [];
  const quantities: unknown[] = [];
  let attempts = 0;
  setup(async (url, init) => {
    if (init?.method === 'POST') {
      attempts++;
      keys.push(new Headers(init.headers).get('Idempotency-Key'));
      quantities.push(JSON.parse(String(init.body)));
      if (attempts === 1) throw new TypeError('network failure');
      return json(stock);
    }
    if (url.includes('/reservations?') || url.includes('/movements?'))
      return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('Physical: 5');
  fireEvent.change(screen.getByLabelText('Receive quantity'), {
    target: { value: '3' },
  });
  await userEvent.click(screen.getByRole('button', { name: 'Receive stock' }));
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'outcome is uncertain',
  );
  expect(
    screen.getByText('Pending stock receipt: 3 units.'),
  ).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Reserve units' })).toBeDisabled();
  await userEvent.click(
    screen.getByRole('button', { name: 'Close inventory' }),
  );
  await userEvent.click(
    screen.getByRole('button', { name: 'Stock for KEY-1' }),
  );
  await userEvent.click(
    await screen.findByRole('button', { name: 'Retry saved operation' }),
  );
  expect(await screen.findByText('Stock received.')).toBeInTheDocument();
  expect(keys).toHaveLength(2);
  expect(keys[0]).toBe(keys[1]);
  expect(quantities).toEqual([{ quantity: 3 }, { quantity: 3 }]);
});

it('shows a definitive conflict and permits an edited command with a fresh key', async () => {
  const keys: (string | null)[] = [];
  let attempts = 0;
  setup(async (url, init) => {
    if (init?.method === 'POST') {
      keys.push(new Headers(init.headers).get('Idempotency-Key'));
      attempts++;
      return attempts === 1
        ? json({ title: 'Insufficient available stock.' }, 409)
        : json(reservation, 201);
    }
    if (url.includes('/reservations?') || url.includes('/movements?'))
      return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('Physical: 5');
  await userEvent.click(screen.getByRole('button', { name: 'Reserve units' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('conflict');
  fireEvent.change(screen.getByLabelText('Reserve quantity'), {
    target: { value: '2' },
  });
  await userEvent.click(screen.getByRole('button', { name: 'Reserve units' }));
  await screen.findByText('Reservation created.');
  expect(keys[0]).not.toBe(keys[1]);
});

it.each(['network', 'malformed', 'inconsistent'])(
  'handles %s stock reads and recovers with refresh',
  async (kind) => {
    let failed = true;
    setup(async (url) => {
      if (url.includes('/reservations?') || url.includes('/movements?'))
        return json(page([]));
      if (!failed) return json(stock);
      if (kind === 'network') throw new TypeError('failure');
      if (kind === 'malformed') return new Response('invalid JSON');
      return json({ ...stock, reserved: 9 });
    });
    await open();
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Unable to load inventory',
    );
    failed = false;
    await userEvent.click(
      screen.getByRole('button', { name: 'Refresh inventory' }),
    );
    expect(await screen.findByText('Physical: 5')).toBeInTheDocument();
  },
);

it('prevents a duplicate click while a command is pending', async () => {
  setup(async (url, init) => {
    if (init?.method === 'POST') return new Promise(() => {});
    if (url.includes('/reservations?') || url.includes('/movements?'))
      return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('Physical: 5');
  await userEvent.click(screen.getByRole('button', { name: 'Receive stock' }));
  await waitFor(() =>
    expect(
      screen.getByRole('button', { name: 'Receive stock' }),
    ).toBeDisabled(),
  );
  expect(screen.getByRole('button', { name: 'Reserve units' })).toBeDisabled();
});

it('paginates movement history independently from reservations', async () => {
  setup(async (url) => {
    if (url.includes('/reservations?')) return json(page([reservation]));
    if (url.includes('/movements?'))
      return json(
        page(
          url.includes('page=2') ? [] : [movement],
          url.includes('page=2') ? 2 : 1,
          21,
        ),
      );
    return json(stock);
  });
  await open();
  await screen.findByText('receipt');
  const nav = screen.getByRole('navigation', { name: 'Movement pages' });
  await userEvent.click(within(nav).getByRole('button', { name: 'Next' }));
  expect(await screen.findByText('No movements.')).toBeInTheDocument();
  expect(within(nav).getByText('Page 2')).toBeInTheDocument();
  expect(
    screen.getByRole('button', {
      name: `Confirm reservation ${reservation.id}`,
    }),
  ).toBeInTheDocument();
});

it('does not let a late unmounted request erase a newer unresolved command', async () => {
  const keys: (string | null)[] = [];
  let resolveOriginal: (response: Response) => void = () => {
    throw new Error('Original request missing');
  };
  setup(async (url, init) => {
    if (init?.method === 'POST') {
      keys.push(new Headers(init.headers).get('Idempotency-Key'));
      if (keys.length === 1)
        return new Promise((resolve) => {
          resolveOriginal = resolve;
        });
      if (keys.length === 3) throw new TypeError('newer operation uncertain');
      return json(stock);
    }
    if (url.includes('/reservations?') || url.includes('/movements?'))
      return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('Physical: 5');
  await userEvent.click(screen.getByRole('button', { name: 'Receive stock' }));
  await userEvent.click(
    screen.getByRole('button', { name: 'Close inventory' }),
  );
  await userEvent.click(
    screen.getByRole('button', { name: 'Stock for KEY-1' }),
  );
  await userEvent.click(
    await screen.findByRole('button', { name: 'Retry saved operation' }),
  );
  await screen.findByText('Stock received.');
  await waitFor(() =>
    expect(screen.getByRole('button', { name: 'Receive stock' })).toBeEnabled(),
  );
  fireEvent.change(screen.getByLabelText('Receive quantity'), {
    target: { value: '2' },
  });
  await userEvent.click(screen.getByRole('button', { name: 'Receive stock' }));
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'outcome is uncertain',
  );
  await act(async () => {
    resolveOriginal(json(stock));
  });
  await userEvent.click(
    screen.getByRole('button', { name: 'Close inventory' }),
  );
  await userEvent.click(
    screen.getByRole('button', { name: 'Stock for KEY-1' }),
  );
  await userEvent.click(
    await screen.findByRole('button', { name: 'Retry saved operation' }),
  );
  await screen.findByText('Stock received.');
  expect(keys).toHaveLength(4);
  expect(keys[1]).toBe(keys[0]);
  expect(keys[2]).not.toBe(keys[0]);
  expect(keys[3]).toBe(keys[2]);
});

it('recovers controls after a transient saved-retry cleanup failure', async () => {
  setup(async (url, init) => {
    if (init?.method === 'POST') return json(stock);
    if (url.includes('/reservations?') || url.includes('/movements?'))
      return json(page([]));
    return json(stock);
  });
  await open();
  await screen.findByText('Physical: 5');
  const remove = vi
    .spyOn(Storage.prototype, 'removeItem')
    .mockImplementationOnce(() => {
      throw new Error('transient storage error');
    });
  try {
    await userEvent.click(
      screen.getByRole('button', { name: 'Receive stock' }),
    );
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'could not be cleared',
    );
    await userEvent.click(
      screen.getByRole('button', { name: 'Retry saved operation' }),
    );
    await waitFor(() =>
      expect(
        screen.getByRole('button', { name: 'Receive stock' }),
      ).toBeEnabled(),
    );
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  } finally {
    remove.mockRestore();
  }
});

it('rejects a non-string reservation status instead of hiding valid actions silently', async () => {
  setup(async (url) => {
    if (url.includes('/reservations?'))
      return json(page([{ ...reservation, status: ['active'] }]));
    if (url.includes('/movements?')) return json(page([]));
    return json(stock);
  });
  await open();
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Unable to load inventory',
  );
});
