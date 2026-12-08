import pytest

from hub.teleop.order import Order, OrderState


def test_an_order_goes_packing_closing_done() -> None:
    order = Order.packing("A1", run=None, timeout_at_s=300.0).closing(done_at_s=10.0).done()

    assert order.status() == {"id": "A1", "state": "done", "reason": ""}


@pytest.mark.parametrize(
    ("order", "step"),
    [
        (Order.packing("A1", None, 1.0), lambda o: o.done()),
        (Order.packing("A1", None, 1.0).closing(2.0), lambda o: o.closing(3.0)),
        (Order.declined("A1", "busy"), lambda o: o.failed("stopped")),
        (Order.declined("A1", "busy"), lambda o: o.closing(1.0)),
        (Order.packing("A1", None, 1.0).failed("stopped"), lambda o: o.failed("again")),
        (Order.packing("A1", None, 1.0).closing(2.0).done(), lambda o: o.done()),
    ],
)
def test_a_transition_from_the_wrong_state_raises(order: Order, step: object) -> None:
    with pytest.raises(ValueError, match=str(order.state)):
        step(order)  # type: ignore[operator]


def test_failed_is_legal_from_packing_and_closing() -> None:
    packing = Order.packing("A1", None, 1.0)

    assert packing.failed("x").state is OrderState.FAILED
    assert packing.closing(2.0).failed("y").state is OrderState.FAILED
