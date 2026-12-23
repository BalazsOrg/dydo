import type { useStoreApi, Viewport } from '@xyflow/react';

/** Every viewport React Flow reported through its public onMoveEnd, oldest first, and the store of the canvas on screen. */
export const flow = { moveEnds: [] as Viewport[], store: null as ReturnType<typeof useStoreApi> | null };

/**
 * The factory each App test file hands `vi.mock('@xyflow/react')`: the real ReactFlow, called through, with each
 * move end it reports while mounted recorded as well. React Flow reports a move end a task after the move, so an
 * unmounted map's late report is dropped.
 */
export async function recordingReactFlow(original: <T>() => Promise<T>) {
  const actual = await original<typeof import('@xyflow/react')>();
  const { useEffect, useRef } = await import('react');
  const ReactFlow = (props: React.ComponentProps<typeof actual.ReactFlow>) => {
    const mounted = useRef(false);
    const store = actual.useStoreApi();
    useEffect(() => {
      mounted.current = true;
      flow.store = store;
      return () => { mounted.current = false; };
    }, [store]);
    return (
      <actual.ReactFlow
        {...props}
        onMoveEnd={(event, viewport) => {
          if (mounted.current) flow.moveEnds.push(viewport);
          props.onMoveEnd?.(event, viewport);
        }}
      />
    );
  };
  return { ...actual, ReactFlow };
}
