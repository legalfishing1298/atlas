import { fireEvent, render, screen, cleanup } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { IntegrationStatus } from './IntegrationStatus';
import type { Collection } from '../api';
afterEach(cleanup);
it('reports service availability separately from gameplay evidence and routes inspection', () => {
  const onNavigate = vi.fn();
  const collection = {
    protocolVersion: 1,
    capabilities: { saveInspection: true, storage: true, recovery: true, nativeWrites: false, transfers: false, cloud: false },
    compatibility: [{ id: 'emerald', name: 'Emerald', read: 'fixture-tested', nativeWrite: 'disabled', transfer: 'disabled', gameplay: 'unverified', evidence: 'Synthetic fixture only', limitations: 'No game loading test' }],
  } as Collection;
  render(<IntegrationStatus collection={collection} onNavigate={onNavigate} />);
  expect(screen.getAllByText('Unavailable')).toHaveLength(3);
  expect(screen.getAllByText('Available')).toHaveLength(3);
  expect(screen.getByText('unverified')).toBeInTheDocument();
  fireEvent.click(screen.getByRole('button', { name: 'Open Transfers' }));
  expect(onNavigate).toHaveBeenCalledWith('Transfers');
});
