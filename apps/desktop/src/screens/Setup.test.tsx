import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { setupStatus } from '../api';
import { Setup } from './Setup';

vi.mock('../api', () => ({ setupStatus: vi.fn() }));
afterEach(cleanup);

it('keeps a failed setup check visible and allows retry before advancing', async () => {
  vi.mocked(setupStatus).mockRejectedValueOnce(new Error('Could not check emulators.'))
    .mockResolvedValueOnce({ completed: false, platform: 'macos', steamDeck: false, emulators: [] });
  render(<Setup reviewSave={vi.fn()} added={vi.fn()} done={vi.fn()} />);
  expect(screen.getByRole('status')).toHaveTextContent('Checking setup');
  expect(await screen.findByRole('alert')).toHaveTextContent('Could not check emulators.');
  expect(screen.getByRole('button', { name: /Next/ })).toBeDisabled();
  fireEvent.click(screen.getByRole('button', { name: 'Retry setup check' }));
  await screen.findByText('This device');
  expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  expect(screen.getByRole('button', { name: /Next/ })).toBeEnabled();
  fireEvent.click(screen.getByRole('button', { name: /Next/ }));
  expect(screen.getByRole('heading', { name: 'Emulators for Mac' })).toBeInTheDocument();
});
