/**
 * Registers the dashboard widget of the polls with the client widget registry. The board
 * computes its content (WebDashboard/RunningPollsWidget) and the core draws it
 * (kleenestar.core.DashboardWidget); this file declares the title and the settings.
 */
webexpress.webui.DashboardWidgets.register("kleenestar_poll_running", {
    title: webexpress.webui.I18N.translate("kleenestar.poll:dashboard.widget.running.title"),
    description: webexpress.webui.I18N.translate("kleenestar.poll:dashboard.widget.running.description"),
    icon: "fas fa-square-poll-vertical",

    settings: [
        {
            key: "limit",
            label: webexpress.webui.I18N.translate("kleenestar.poll:dashboard.widget.running.limit"),
            type: "number",
            default: "5",
            min: 1,
            max: 20
        },
        {
            key: "unvoted",
            label: webexpress.webui.I18N.translate("kleenestar.poll:dashboard.widget.running.unvoted"),
            type: "checkbox",
            default: "false"
        }
    ],

    /**
     * Draws the running polls the board computed.
     * @param {HTMLElement} container - The widget body element.
     * @param {object} data - The widget of the board.
     */
    render: function (container, data) {
        kleenestar.core.DashboardWidget.render(container, data);
    }
});
