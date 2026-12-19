# Fluid (liquid) pipe network

fluid-pump-window-title = Fluid Pump Control
fluid-pump-enabled-label = Pump enabled
fluid-pump-throughput-label = Pump throughput
fluid-pump-entity-name = fluid pump
fluid-pump-entity-desc = Increases the rate at which liquid solution travels through a connected fluid pipe network. Has a control window to adjust the pumping throughput.

# Empty (fluid storage) tank
fluid-tank-full-name = industrial water tank
fluid-tank-full-desc = A large industrial water tank holding water, supplying a fluid pipe network.
fluid-tank-empty-name = empty industrial tank
fluid-tank-empty-desc = A large industrial storage tank. Accepts and stores liquid solution pumped in through a fluid pipe network.

# Fluid analyzer
fluid-analyzer-entity-name = fluid analyzer
fluid-analyzer-entity-desc = A handheld device for inspecting a fluid pipe network: it reports the network's ports, throughput and the contents of each connected tank.
fluid-analyzer-window-title = Fluid Analyzer
fluid-analyzer-no-network = No fluid network detected.
fluid-analyzer-network-header = Network summary
fluid-analyzer-ports-header = Ports
fluid-analyzer-supply = [color=#7fd0f0]SUPPLY[/color]
fluid-analyzer-demand = [color=#f0a050]DEMAND[/color]
fluid-analyzer-throughput = Throughput: {$rate} u/s
fluid-analyzer-pump = Pump: {$summary}
fluid-analyzer-pump-on = {$rate} u/s (on)
fluid-analyzer-pump-off = off
fluid-analyzer-port-line = {$role} {$name} - {$solution}
fluid-analyzer-empty = empty
fluid-analyzer-tank-contents = {$name}: {$contents}
fluid-analyzer-scan-hint = Use on a fluid pipe, pump, tank or machine inlet to analyze the network.

# Fluid valve
fluid-valve-system-examined = The valve is [color={$statusColor}]{$open ->
    [true] open
    *[false] closed
}[/color].
