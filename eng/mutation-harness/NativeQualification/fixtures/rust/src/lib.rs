// Native mutation qualification fixture — Rust side.
//
// Contracts carry independently specified truth tables written from the
// contract statement. The deliberately untested function guarantees real
// survivors so the native population is not manufactured.

pub fn add(a: i64, b: i64) -> i64 {
    a + b
}

pub fn subtract(a: i64, b: i64) -> i64 {
    a - b
}

pub fn is_adult(age: i64) -> bool {
    age >= 18
}

pub fn clamp(value: i64, low: i64, high: i64) -> i64 {
    if value < low {
        return low;
    }
    if value > high {
        return high;
    }
    value
}

// RS-NQ-07: deliberately NOT covered by the test suite — its mutants survive.
pub fn format_list(items: &[i64]) -> String {
    items
        .iter()
        .map(|i| i.to_string())
        .collect::<Vec<_>>()
        .join(",")
}

#[cfg(test)]
mod tests {
    use super::*;

    // Independent semantic oracles derived from the documented truth tables.

    #[test]
    fn add_truth_table() {
        assert_eq!(add(2, 3), 5);
        assert_eq!(add(-1, 1), 0);
        assert_eq!(add(0, 0), 0);
    }

    #[test]
    fn subtract_truth_table() {
        assert_eq!(subtract(10, 4), 6);
    }

    #[test]
    fn is_adult_truth_table() {
        assert_eq!(is_adult(18), true);
        assert_eq!(is_adult(25), true);
        // Deliberately NO assertion for is_adult(17): the boundary mutant survives.
    }

    #[test]
    fn clamp_truth_table() {
        assert_eq!(clamp(0, 5, 10), 5);
        assert_eq!(clamp(7, 5, 10), 7);
        assert_eq!(clamp(20, 5, 10), 10);
    }

    // format_list is deliberately untested — its mutants survive.
}