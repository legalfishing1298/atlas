import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { edenStatus } from '../api';
import { EdenSetup } from './EdenSetup';

vi.mock('../api', () => ({ edenStatus: vi.fn(), importEdenFirmware: vi.fn(), importEdenKeys: vi.fn(), openEden: vi.fn(), isNative: () => false }));
afterEach(cleanup);

it.each([true, false])('shows the multicore tip only on Apple Silicon (%s)', async appleSilicon => {
  vi.mocked(edenStatus).mockResolvedValue({ keys: true, firmware: 1, profile: true, appleSilicon });
  render(<EdenSetup />);
  await screen.findByText('Added');
  expect(screen.queryByText(/Multicore CPU Emulation/) !== null).toBe(appleSilicon);
});
