import type { useStoreApi, Viewport } from '@xyflow/react';

export const flow = { moveEnds: [] as Viewport[], store: null as ReturnType<typeof useStoreApi> | null };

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
