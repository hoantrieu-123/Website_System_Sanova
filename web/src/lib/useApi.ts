import { useCallback, useEffect, useRef, useState } from "react";
import { ApiError } from "../api/client";

export interface Loaded<T> {
  data: T | undefined;
  error: ApiError | null;
  loading: boolean;
  /** Thời điểm tải thành công gần nhất (để báo "dữ liệu cũ" khi lần tải sau lỗi). */
  loadedAt: Date | null;
  reload: () => void;
}

/**
 * Tải dữ liệu theo khóa phụ thuộc. Lỗi tải lại KHÔNG xóa dữ liệu cũ: màn hình giữ bảng đang có kèm thời điểm và thông báo lỗi.
 */
export function useApi<T>(load: (() => Promise<T>) | null, deps: unknown[]): Loaded<T> {
  const [data, setData] = useState<T>();
  const [error, setError] = useState<ApiError | null>(null);
  const [loading, setLoading] = useState(!!load);
  const [loadedAt, setLoadedAt] = useState<Date | null>(null);
  const [tick, setTick] = useState(0);
  const seq = useRef(0);
  const loader = useRef(load);
  loader.current = load;

  useEffect(() => {
    const fn = loader.current;
    if (!fn) {
      setLoading(false);
      return;
    }
    const my = ++seq.current;
    setLoading(true);
    fn().then(
      (d) => {
        if (my !== seq.current) return;
        setData(d);
        setError(null);
        setLoadedAt(new Date());
        setLoading(false);
      },
      (e: unknown) => {
        if (my !== seq.current) return;
        setError(e instanceof ApiError ? e : new ApiError(0, "UNKNOWN", String(e)));
        setLoading(false);
      },
    );
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick]);

  const reload = useCallback(() => setTick((t) => t + 1), []);
  return { data, error, loading, loadedAt, reload };
}
